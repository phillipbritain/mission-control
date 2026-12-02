using MissionControl.Server.Projects;

namespace MissionControl.Server.Status;

/// <summary>Reads a project's exceptions, logs and viewer numbers from its Application Insights.</summary>
public interface ITelemetrySource
{
    /// <summary>The kinds of exception thrown in the last seven days, the most recent first.</summary>
    Task<IReadOnlyList<ProjectException>> GetExceptionsAsync(Project project, CancellationToken cancellationToken);

    /// <summary>The most recent log lines matching the search, the newest first.</summary>
    Task<IReadOnlyList<LogLine>> SearchLogsAsync(Project project, LogSearch search, CancellationToken cancellationToken);

    /// <summary>Page views over time, unique and returning viewers, and viewer locations for the period.</summary>
    Task<ProjectViewers> GetViewersAsync(Project project, ViewerPeriod period, CancellationToken cancellationToken);

    /// <summary>Total page views and unique viewers (with user_Id) over the last seven days.</summary>
    Task<WeeklyPageViews> GetWeeklyPageViewsAsync(Project project, CancellationToken cancellationToken);
}

/// <summary>Seven-day page view summary from Application Insights.</summary>
public sealed record WeeklyPageViews(long Views, long UniqueViewers);
