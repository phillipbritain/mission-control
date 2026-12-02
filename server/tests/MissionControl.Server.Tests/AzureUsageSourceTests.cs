using System.Text.Json;
using Azure.Monitor.Query.Logs.Models;
using MissionControl.Server.Usage;

namespace MissionControl.Server.Tests;

public sealed class AzureUsageSourceTests
{
    [Fact]
    public void Summarizes_container_app_metrics_against_configured_limits()
    {
        using var json = JsonDocument.Parse("""
            {
              "value": [
                {
                  "name": { "value": "UsageNanoCores" },
                  "timeseries": [{
                    "data": [
                      { "average": 50000000, "maximum": 100000000 },
                      { "average": 150000000, "maximum": 200000000 }
                    ]
                  }]
                },
                {
                  "name": { "value": "WorkingSetBytes" },
                  "timeseries": [{
                    "data": [
                      { "average": 104857600, "maximum": 209715200 },
                      { "average": 314572800, "maximum": 419430400 }
                    ]
                  }]
                },
                {
                  "name": { "value": "Replicas" },
                  "timeseries": [{
                    "data": [
                      { "average": 1.0, "maximum": 1.0 },
                      { "average": 1.0, "maximum": 2.0 }
                    ]
                  }]
                }
              ]
            }
            """);

        var metrics = AzureUsageSource.ReadMetrics(json.RootElement, new ContainerLimits(0.25, 512, 1, 1));

        Assert.NotNull(metrics.Cpu);
        Assert.Equal(0.1, metrics.Cpu.Average, precision: 4);
        Assert.Equal(0.2, metrics.Cpu.Max, precision: 4);
        Assert.Equal(0.25, metrics.Cpu.Limit);

        Assert.NotNull(metrics.Memory);
        Assert.Equal(200, metrics.Memory.Average, precision: 1);
        Assert.Equal(400, metrics.Memory.Max, precision: 1);
        Assert.Equal(512, metrics.Memory.Limit);

        Assert.NotNull(metrics.Replicas);
        Assert.Equal(1.0, metrics.Replicas.Average, precision: 2);
        Assert.Equal(2.0, metrics.Replicas.Max, precision: 2);
        Assert.Equal(1, metrics.Replicas.MinConfigured);
        Assert.Equal(1, metrics.Replicas.MaxConfigured);
    }

    [Theory]
    [InlineData("0.5Gi", 512.0)]
    [InlineData("1Gi", 1024.0)]
    [InlineData("256Mi", 256.0)]
    [InlineData("1.5Gi", 1536.0)]
    [InlineData(null, null)]
    [InlineData("invalid", null)]
    public void Parses_container_memory_limits_to_mebibytes(string? raw, double? expectedMiB)
    {
        Assert.Equal(expectedMiB, AzureUsageSource.ParseMemoryMiB(raw));
    }

    [Fact]
    public void Summarizes_telemetry_against_the_free_allowance_and_daily_cap()
    {
        var today = new DateOnly(2026, 12, 5);
        LogsTableRow[] rows =
        [
            Row("2026-12-05T00:00:00Z", 0.03),
            Row("2026-12-04T00:00:00Z", 0.12),
            Row("2026-12-01T00:00:00Z", 0.05),
            Row("2026-11-30T00:00:00Z", 0.09), // in last 7 days, but prior month
        ];

        var telemetry = AzureUsageSource.SummarizeTelemetry(rows, dailyCapGb: 0.15, today);

        Assert.Equal(0.20, telemetry.MonthToDateGb, precision: 4);
        Assert.Equal(5.0, telemetry.FreeAllowanceGb);
        Assert.Equal(0.15, telemetry.DailyCapGb);
        Assert.Equal(7, telemetry.Days.Count);
        Assert.Equal(new DateOnly(2026, 11, 29), telemetry.Days[0].Date);
        Assert.Equal(0, telemetry.Days[0].Gb);
        Assert.Equal(new DateOnly(2026, 12, 4), telemetry.Days[5].Date);
        Assert.Equal(0.12, telemetry.Days[5].Gb, precision: 4);
        Assert.Equal(80.0, telemetry.Days[5].PercentOfCap!.Value, precision: 1);
        Assert.Equal(0.12, telemetry.PeakDayGb, precision: 4);
        Assert.Equal(80.0, telemetry.PeakPercentOfCap!.Value, precision: 1);
    }

    [Fact]
    public void Leaves_cap_percentages_empty_when_the_workspace_is_uncapped()
    {
        var today = new DateOnly(2026, 12, 5);
        LogsTableRow[] rows = [Row("2026-12-05T00:00:00Z", 0.05)];

        var telemetry = AzureUsageSource.SummarizeTelemetry(rows, dailyCapGb: -1, today);

        Assert.Null(telemetry.DailyCapGb);
        Assert.Null(telemetry.PeakPercentOfCap);
        Assert.All(telemetry.Days, day => Assert.Null(day.PercentOfCap));
    }

    private static LogsTableRow Row(string day, double gb) =>
        LogsQueryModelFactory.LogsTableRow(
            [
                LogsQueryModelFactory.LogsTableColumn("Day", LogsColumnType.Datetime),
                LogsQueryModelFactory.LogsTableColumn("Gb", LogsColumnType.Real),
            ],
            [day, gb]);
}
