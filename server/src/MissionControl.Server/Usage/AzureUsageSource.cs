using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Azure;
using Azure.Core;
using Azure.Monitor.Query.Logs;
using Azure.Monitor.Query.Logs.Models;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;

namespace MissionControl.Server.Usage;

/// <summary>
/// Reads a project's Container App metrics (CPU, memory, replicas) from Azure Monitor and its
/// billable telemetry ingestion against the 5 GB free allowance and workspace daily cap.
/// </summary>
internal sealed class AzureUsageSource(
    HttpClient http,
    TokenCredential credential,
    LogsQueryClient logs,
    AzureOptions azure,
    TimeProvider? clock = null) : IUsageSource
{
    public const int RangeDays = 7;
    public const double FreeAllowanceGb = 5.0;

    private const double NanoCoresPerCore = 1_000_000_000.0;
    private const double BytesPerMiB = 1024.0 * 1024.0;
    private static readonly string[] ManagementScope = ["https://management.azure.com/.default"];

    private const string UsageQuery = """
        Usage
        | where IsBillable == true
        | summarize Gb = sum(Quantity) / 1000.0 by Day = startofday(TimeGenerated)
        | order by Day desc
        """;

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public async Task<ProjectUsage> GetAsync(Project project, CancellationToken cancellationToken)
    {
        var subscriptionId = azure.RequireSubscriptionId();
        var now = _clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var metricsTask = ReadContainerMetricsAsync(subscriptionId, project, now, cancellationToken);
        var telemetryTask = ReadTelemetryUsageAsync(subscriptionId, project, today, cancellationToken);

        var (metrics, metricsProblem) = await metricsTask;
        var (telemetry, telemetryProblem) = await telemetryTask;

        var problems = new[] { metricsProblem, telemetryProblem }.OfType<string>().ToList();
        return new ProjectUsage(RangeDays, metrics?.Cpu, metrics?.Memory, metrics?.Replicas, telemetry, problems);
    }

    private async Task<(ContainerMetrics? Metrics, string? Problem)> ReadContainerMetricsAsync(
        string subscriptionId, Project project, DateTimeOffset now, CancellationToken cancellationToken)
    {
        try
        {
            var appPath = $"subscriptions/{subscriptionId}/resourceGroups/{project.ResourceGroup}/providers/Microsoft.App/containerApps/{project.ContainerApp}";
            var limitsTask = GetJsonAsync($"{appPath}?api-version=2025-01-01", cancellationToken);

            var start = now.AddDays(-RangeDays).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            var end = now.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            var metricsPath = $"{appPath}/providers/microsoft.insights/metrics?api-version=2023-10-01&metricnames=UsageNanoCores,WorkingSetBytes,Replicas&timespan={start}/{end}&interval=PT1H&aggregation=Average,Maximum";
            var metricsTask = GetJsonAsync(metricsPath, cancellationToken);

            using var appJson = await limitsTask;
            using var metricsJson = await metricsTask;

            var limits = ReadLimits(appJson.RootElement);
            return (ReadMetrics(metricsJson.RootElement, limits), null);
        }
        catch (RequestFailedException error)
        {
            return (null, $"Azure Monitor metrics failed: {StatusEndpoints.Describe(error)}");
        }
        catch (HttpRequestException error)
        {
            return (null, $"Azure Monitor metrics failed: {error.Message}");
        }
    }

    private async Task<(TelemetryUsage? Telemetry, string? Problem)> ReadTelemetryUsageAsync(
        string subscriptionId, Project project, DateOnly today, CancellationToken cancellationToken)
    {
        try
        {
            var appInsightsPath = $"subscriptions/{subscriptionId}/resourceGroups/{project.ResourceGroup}/providers/Microsoft.Insights/components/{project.AppInsights}?api-version=2020-02-02";
            using var appInsightsJson = await GetJsonAsync(appInsightsPath, cancellationToken);

            var workspaceId = appInsightsJson.RootElement
                .GetProperty("properties")
                .TryGetProperty("WorkspaceResourceId", out var wsProp)
                ? wsProp.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(workspaceId))
                return (null, "Application Insights has no linked Log Analytics workspace");

            using var workspaceJson = await GetJsonAsync($"{workspaceId.TrimStart('/')}?api-version=2023-09-01", cancellationToken);
            var props = workspaceJson.RootElement.GetProperty("properties");
            var customerId = props.GetProperty("customerId").GetString();
            if (string.IsNullOrWhiteSpace(customerId))
                return (null, "Log Analytics workspace has no customerId");

            double? dailyCapGb = null;
            if (props.TryGetProperty("workspaceCapping", out var capping) &&
                capping.TryGetProperty("dailyQuotaGb", out var quota) &&
                quota.ValueKind == JsonValueKind.Number)
            {
                dailyCapGb = quota.GetDouble();
            }

            // Cover both the full calendar month (up to 31 days) and the trailing 7-day window.
            var result = await logs.QueryWorkspaceAsync(customerId, UsageQuery,
                new LogsQueryTimeRange(TimeSpan.FromDays(35)), cancellationToken: cancellationToken);
            return (SummarizeTelemetry(result.Value.Table.Rows, dailyCapGb, today), null);
        }
        catch (RequestFailedException error)
        {
            return (null, $"Log Analytics usage failed: {StatusEndpoints.Describe(error)}");
        }
        catch (HttpRequestException error)
        {
            return (null, $"Log Analytics usage failed: {error.Message}");
        }
    }

    private async Task<JsonDocument> GetJsonAsync(string relativePath, CancellationToken cancellationToken)
    {
        var token = await credential.GetTokenAsync(new TokenRequestContext(ManagementScope), cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, relativePath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Azure answered {(int)response.StatusCode} {response.ReasonPhrase} for {relativePath}", null, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    internal static ContainerLimits ReadLimits(JsonElement app)
    {
        double? cpu = null;
        double? memoryMiB = null;
        int? minReplicas = null;
        int? maxReplicas = null;

        if (app.TryGetProperty("properties", out var properties) &&
            properties.TryGetProperty("template", out var template))
        {
            if (template.TryGetProperty("containers", out var containers) &&
                containers.ValueKind == JsonValueKind.Array &&
                containers.GetArrayLength() > 0)
            {
                var container = containers[0];
                if (container.TryGetProperty("resources", out var resources))
                {
                    if (resources.TryGetProperty("cpu", out var cpuProp) && cpuProp.ValueKind == JsonValueKind.Number)
                        cpu = cpuProp.GetDouble();
                    if (resources.TryGetProperty("memory", out var memProp) && memProp.ValueKind == JsonValueKind.String)
                        memoryMiB = ParseMemoryMiB(memProp.GetString());
                }
            }

            if (template.TryGetProperty("scale", out var scale))
            {
                if (scale.TryGetProperty("minReplicas", out var minProp) && minProp.ValueKind == JsonValueKind.Number)
                    minReplicas = minProp.GetInt32();
                if (scale.TryGetProperty("maxReplicas", out var maxProp) && maxProp.ValueKind == JsonValueKind.Number)
                    maxReplicas = maxProp.GetInt32();
            }
        }

        return new ContainerLimits(cpu, memoryMiB, minReplicas, maxReplicas);
    }

    internal static ContainerMetrics ReadMetrics(JsonElement root, ContainerLimits limits)
    {
        MetricSummary? cpu = null;
        MetricSummary? memory = null;
        ReplicaSummary? replicas = null;

        if (!root.TryGetProperty("value", out var values) || values.ValueKind != JsonValueKind.Array)
            return new ContainerMetrics(null, null, null);

        foreach (var metric in values.EnumerateArray())
        {
            var name = metric.GetProperty("name").GetProperty("value").GetString();
            var (avg, max) = AggregateMetric(metric);
            if (avg is null || max is null) continue;

            switch (name)
            {
                case "UsageNanoCores":
                    cpu = new MetricSummary(avg.Value / NanoCoresPerCore, max.Value / NanoCoresPerCore, limits.CpuCores);
                    break;
                case "WorkingSetBytes":
                    memory = new MetricSummary(avg.Value / BytesPerMiB, max.Value / BytesPerMiB, limits.MemoryMiB);
                    break;
                case "Replicas":
                    replicas = new ReplicaSummary(avg.Value, max.Value, limits.MinReplicas, limits.MaxReplicas);
                    break;
            }
        }

        return new ContainerMetrics(cpu, memory, replicas);
    }

    private static (double? Average, double? Max) AggregateMetric(JsonElement metric)
    {
        if (!metric.TryGetProperty("timeseries", out var series) || series.ValueKind != JsonValueKind.Array)
            return (null, null);

        double sum = 0;
        var count = 0;
        double? max = null;

        foreach (var entry in series.EnumerateArray())
        {
            if (!entry.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
                continue;
            foreach (var point in data.EnumerateArray())
            {
                if (point.TryGetProperty("average", out var avgProp) && avgProp.ValueKind == JsonValueKind.Number)
                {
                    sum += avgProp.GetDouble();
                    count++;
                }
                if (point.TryGetProperty("maximum", out var maxProp) && maxProp.ValueKind == JsonValueKind.Number)
                {
                    var val = maxProp.GetDouble();
                    max = max is null ? val : Math.Max(max.Value, val);
                }
            }
        }

        return count == 0 ? (null, max) : (sum / count, max ?? (sum / count));
    }

    internal static double? ParseMemoryMiB(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var trimmed = raw.Trim();
        if (trimmed.EndsWith("Gi", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(trimmed[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var gi))
            return gi * 1024.0;
        if (trimmed.EndsWith("Mi", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(trimmed[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var mi))
            return mi;
        return null;
    }

    internal static TelemetryUsage SummarizeTelemetry(IEnumerable<LogsTableRow> rows, double? dailyCapGb, DateOnly today)
    {
        var cap = dailyCapGb is > 0 ? dailyCapGb : null;
        var byDay = new Dictionary<DateOnly, double>();
        double mtdGb = 0;

        foreach (var row in rows)
        {
            var timestamp = row.GetDateTimeOffset("Day");
            if (timestamp is null) continue;
            var day = DateOnly.FromDateTime(timestamp.Value.UtcDateTime);
            var gb = row.GetDouble("Gb") ?? 0;

            byDay[day] = byDay.GetValueOrDefault(day) + gb;
            if (day.Year == today.Year && day.Month == today.Month && day <= today)
                mtdGb += gb;
        }

        var days = new List<DailyTelemetry>(RangeDays);
        for (var offset = RangeDays - 1; offset >= 0; offset--)
        {
            var date = today.AddDays(-offset);
            var gb = byDay.GetValueOrDefault(date);
            var pct = cap is { } c ? (gb / c) * 100.0 : (double?)null;
            days.Add(new DailyTelemetry(date, gb, pct));
        }

        var peakDayGb = days.Count > 0 ? days.Max(d => d.Gb) : 0;
        var peakPercent = cap is { } c2 ? (peakDayGb / c2) * 100.0 : (double?)null;
        return new TelemetryUsage(mtdGb, FreeAllowanceGb, cap, days, peakDayGb, peakPercent);
    }
}
