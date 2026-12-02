namespace MissionControl.Server.Status;

/// <summary>A line a project's server logged, as App Insights keeps it.</summary>
/// <param name="Severity">0 Verbose, 1 Information, 2 Warning, 3 Error, 4 Critical.</param>
public sealed record LogLine(DateTimeOffset Time, int Severity, string Category, string Message);
