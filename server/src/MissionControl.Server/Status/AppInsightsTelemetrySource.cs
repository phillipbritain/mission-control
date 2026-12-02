using Azure.Core;
using Azure.Monitor.Query.Logs;
using MissionControl.Server.Projects;

namespace MissionControl.Server.Status;

/// <summary>Runs <see cref="TelemetryQueries"/> on a project's Application Insights resource.</summary>
internal sealed class AppInsightsTelemetrySource(LogsQueryClient logs, AzureOptions azure) : ITelemetrySource
{
    public async Task<IReadOnlyList<ProjectException>> GetExceptionsAsync(Project project, CancellationToken cancellationToken)
    {
        var result = await logs.QueryResourceAsync(Resource(project), TelemetryQueries.Exceptions,
            new LogsQueryTimeRange(TelemetryQueries.ExceptionsRange), cancellationToken: cancellationToken);
        return result.Value.Table.Rows.Select(TelemetryQueries.ReadException).ToList();
    }

    public async Task<IReadOnlyList<LogLine>> SearchLogsAsync(Project project, LogSearch search, CancellationToken cancellationToken)
    {
        var result = await logs.QueryResourceAsync(Resource(project), TelemetryQueries.Logs(search),
            new LogsQueryTimeRange(search.Range), cancellationToken: cancellationToken);
        return result.Value.Table.Rows.Select(TelemetryQueries.ReadLogLine).ToList();
    }

    public async Task<WeeklyPageViews> GetWeeklyPageViewsAsync(Project project, CancellationToken cancellationToken)
    {
        var result = await logs.QueryResourceAsync(Resource(project), TelemetryQueries.WeeklyPageViews,
            new LogsQueryTimeRange(TelemetryQueries.ExceptionsRange), cancellationToken: cancellationToken);
        var row = result.Value.Table.Rows.FirstOrDefault();
        return row is null ? new WeeklyPageViews(0, 0) : TelemetryQueries.ReadWeeklyPageViews(row);
    }

    private ResourceIdentifier Resource(Project project) => new(
        $"/subscriptions/{azure.RequireSubscriptionId()}/resourceGroups/{project.ResourceGroup}/providers/Microsoft.Insights/components/{project.AppInsights}");
}
