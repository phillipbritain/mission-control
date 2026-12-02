namespace MissionControl.Server.Usage;

/// <summary>A project's container resource usage and telemetry ingestion over the last seven days.</summary>
public sealed record ProjectUsage(
    int RangeDays,
    MetricSummary? Cpu,
    MetricSummary? Memory,
    ReplicaSummary? Replicas,
    TelemetryUsage? Telemetry,
    IReadOnlyList<string> Problems);

/// <summary>Average and peak usage of one resource (CPU cores or memory in MiB) against its configured limit.</summary>
public sealed record MetricSummary(double Average, double Max, double? Limit);

/// <summary>Container App replica count over the period, alongside its configured min/max scale.</summary>
public sealed record ReplicaSummary(double Average, double Max, int? MinConfigured, int? MaxConfigured);

/// <summary>Billable Log Analytics ingestion against the 5 GB/month free allowance and the workspace's daily cap.</summary>
public sealed record TelemetryUsage(
    double MonthToDateGb,
    double FreeAllowanceGb,
    double? DailyCapGb,
    IReadOnlyList<DailyTelemetry> Days,
    double PeakDayGb,
    double? PeakPercentOfCap);

public sealed record DailyTelemetry(DateOnly Date, double Gb, double? PercentOfCap);

internal sealed record ContainerLimits(double? CpuCores, double? MemoryMiB, int? MinReplicas, int? MaxReplicas);

internal sealed record ContainerMetrics(MetricSummary? Cpu, MetricSummary? Memory, ReplicaSummary? Replicas);
