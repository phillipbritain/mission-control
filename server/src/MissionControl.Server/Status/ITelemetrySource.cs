using MissionControl.Server.Projects;

namespace MissionControl.Server.Status;

/// <summary>Reads a project's exceptions and logs from its Application Insights.</summary>
public interface ITelemetrySource
{
    /// <summary>The kinds of exception thrown in the last seven days, the most recent first.</summary>
    Task<IReadOnlyList<ProjectException>> GetExceptionsAsync(Project project, CancellationToken cancellationToken);

    /// <summary>The most recent log lines matching the search, the newest first.</summary>
    Task<IReadOnlyList<LogLine>> SearchLogsAsync(Project project, LogSearch search, CancellationToken cancellationToken);
}
