using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Azure.Core;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;

namespace MissionControl.Server.Costs;

/// <summary>
/// Reads a project's month-to-date spend and month-end estimate from Azure Cost Management for its
/// resource group. Uses Azure's forecast when available, falling back to linear projection.
/// </summary>
internal sealed class AzureCostsSource(
    HttpClient http,
    TokenCredential credential,
    AzureOptions azure,
    TimeProvider? clock = null) : ICostsSource
{
    private static readonly string[] ManagementScope = ["https://management.azure.com/.default"];
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public async Task<ProjectCosts> GetAsync(Project project, CancellationToken cancellationToken)
    {
        var subscriptionId = azure.RequireSubscriptionId();
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
        var periodStart = new DateOnly(today.Year, today.Month, 1);
        var periodEnd = new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));

        var scope = $"subscriptions/{subscriptionId}/resourceGroups/{project.ResourceGroup}/providers/Microsoft.CostManagement";
        var forecastPayload = new
        {
            type = "ActualCost",
            timeframe = "Custom",
            timePeriod = new
            {
                from = $"{periodStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}T00:00:00Z",
                to = $"{periodEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}T23:59:59Z",
            },
            dataset = new
            {
                granularity = "Monthly",
                aggregation = new
                {
                    totalCost = new { name = "Cost", function = "Sum" },
                },
            },
            includeActualCost = true,
            includeFreshPartialCost = true,
        };

        try
        {
            using var forecastJson = await PostJsonAsync($"{scope}/forecast?api-version=2023-11-01", forecastPayload, cancellationToken);
            return ReadForecast(forecastJson.RootElement, today);
        }
        catch (HttpRequestException error) when (error.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.NotFound)
        {
            var actualPayload = new
            {
                type = "ActualCost",
                timeframe = "MonthToDate",
                dataset = new
                {
                    granularity = "None",
                    aggregation = new
                    {
                        totalCost = new { name = "Cost", function = "Sum" },
                    },
                },
            };
            using var actualJson = await PostJsonAsync($"{scope}/query?api-version=2023-11-01", actualPayload, cancellationToken);
            return ReadForecast(actualJson.RootElement, today);
        }
    }

    private async Task<JsonDocument> PostJsonAsync(string relativePath, object payload, CancellationToken cancellationToken)
    {
        var token = await credential.GetTokenAsync(new TokenRequestContext(ManagementScope), cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, relativePath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Azure Cost Management answered {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    internal static ProjectCosts ReadForecast(JsonElement root, DateOnly today)
    {
        var periodStart = new DateOnly(today.Year, today.Month, 1);
        var daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
        var periodEnd = new DateOnly(today.Year, today.Month, daysInMonth);

        var props = root.GetProperty("properties");
        var columns = props.GetProperty("columns");
        var costIndex = -1;
        var statusIndex = -1;
        var currencyIndex = -1;

        var index = 0;
        foreach (var col in columns.EnumerateArray())
        {
            var name = col.GetProperty("name").GetString();
            if (string.Equals(name, "Cost", StringComparison.OrdinalIgnoreCase)) costIndex = index;
            else if (string.Equals(name, "CostStatus", StringComparison.OrdinalIgnoreCase)) statusIndex = index;
            else if (string.Equals(name, "Currency", StringComparison.OrdinalIgnoreCase)) currencyIndex = index;
            index++;
        }

        decimal actual = 0m;
        decimal forecast = 0m;
        var hasForecast = false;
        var currency = "USD";

        foreach (var row in props.GetProperty("rows").EnumerateArray())
        {
            var cost = costIndex >= 0 && row[costIndex].ValueKind == JsonValueKind.Number
                ? row[costIndex].GetDecimal()
                : 0m;
            if (currencyIndex >= 0 && row[currencyIndex].ValueKind == JsonValueKind.String)
                currency = row[currencyIndex].GetString() ?? currency;

            var status = statusIndex >= 0 && row[statusIndex].ValueKind == JsonValueKind.String
                ? row[statusIndex].GetString()
                : "Actual";

            if (string.Equals(status, "Forecast", StringComparison.OrdinalIgnoreCase))
            {
                forecast += cost;
                hasForecast = true;
            }
            else
            {
                actual += cost;
            }
        }

        if (hasForecast)
            return new ProjectCosts(actual, actual + forecast, currency, "Azure forecast", periodStart, periodEnd);

        var projected = actual > 0m ? Math.Round(actual * daysInMonth / today.Day, 4) : 0m;
        return new ProjectCosts(actual, projected, currency, "Linear projection", periodStart, periodEnd);
    }
}
