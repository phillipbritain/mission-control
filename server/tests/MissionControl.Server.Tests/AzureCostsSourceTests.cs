using System.Text.Json;
using MissionControl.Server.Costs;

namespace MissionControl.Server.Tests;

public sealed class AzureCostsSourceTests
{
    [Fact]
    public void Combines_actual_and_forecast_rows_into_a_month_estimate()
    {
        using var json = JsonDocument.Parse("""
            {
              "properties": {
                "columns": [
                  { "name": "Cost", "type": "Number" },
                  { "name": "BillingMonth", "type": "Datetime" },
                  { "name": "CostStatus", "type": "String" },
                  { "name": "Currency", "type": "String" }
                ],
                "rows": [
                  [ 0.42, "2026-12-01T00:00:00", "Actual", "USD" ],
                  [ 2.58, "2026-12-01T00:00:00", "Forecast", "USD" ]
                ]
              }
            }
            """);

        var costs = AzureCostsSource.ReadForecast(json.RootElement, new DateOnly(2026, 12, 5));

        Assert.Equal(0.42m, costs.MonthToDate);
        Assert.Equal(3.00m, costs.EstimatedMonth);
        Assert.Equal("USD", costs.Currency);
        Assert.Equal("Azure forecast", costs.EstimateSource);
        Assert.Equal(new DateOnly(2026, 12, 1), costs.PeriodStart);
        Assert.Equal(new DateOnly(2026, 12, 31), costs.PeriodEnd);
    }

    [Fact]
    public void Projects_linearly_when_azure_returns_actual_cost_without_a_forecast()
    {
        using var json = JsonDocument.Parse("""
            {
              "properties": {
                "columns": [
                  { "name": "Cost", "type": "Number" },
                  { "name": "CostStatus", "type": "String" },
                  { "name": "Currency", "type": "String" }
                ],
                "rows": [
                  [ 1.50, "Actual", "USD" ]
                ]
              }
            }
            """);

        // Day 15 of a 30-day month -> linear projection is 2x actual.
        var costs = AzureCostsSource.ReadForecast(json.RootElement, new DateOnly(2026, 11, 15));

        Assert.Equal(1.50m, costs.MonthToDate);
        Assert.Equal(3.00m, costs.EstimatedMonth);
        Assert.Equal("Linear projection", costs.EstimateSource);
    }

    [Fact]
    public void Returns_zero_when_a_resource_group_has_no_cost_rows_yet()
    {
        using var json = JsonDocument.Parse("""
            {
              "properties": {
                "columns": [
                  { "name": "Cost", "type": "Number" },
                  { "name": "Currency", "type": "String" }
                ],
                "rows": []
              }
            }
            """);

        var costs = AzureCostsSource.ReadForecast(json.RootElement, new DateOnly(2026, 12, 2));

        Assert.Equal(0m, costs.MonthToDate);
        Assert.Equal(0m, costs.EstimatedMonth);
        Assert.Equal("USD", costs.Currency);
    }
}
