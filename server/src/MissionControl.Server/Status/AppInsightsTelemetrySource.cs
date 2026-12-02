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

    public async Task<ProjectViewers> GetViewersAsync(Project project, ViewerPeriod period, CancellationToken cancellationToken)
    {
        var resource = Resource(project);
        var periodRange = new LogsQueryTimeRange(period.Range);

        var viewsTask = logs.QueryResourceAsync(resource, TelemetryQueries.PageViews(period), periodRange, cancellationToken: cancellationToken);
        var countsTask = logs.QueryResourceAsync(resource, TelemetryQueries.UniqueAndReturningViewers(period),
            new LogsQueryTimeRange(TelemetryQueries.RetentionRange), cancellationToken: cancellationToken);
        var locationsTask = logs.QueryResourceAsync(resource, TelemetryQueries.ViewerLocations, periodRange, cancellationToken: cancellationToken);

        await Task.WhenAll(viewsTask, countsTask, locationsTask);

        var buckets = viewsTask.Result.Value.Table.Rows.Select(TelemetryQueries.ReadPageViewBucket).ToList();
        var (unique, returning) = countsTask.Result.Value.Table.Rows.FirstOrDefault() is { } row
            ? TelemetryQueries.ReadViewerCounts(row)
            : (0L, 0L);
        var locations = locationsTask.Result.Value.Table.Rows.Select(TelemetryQueries.ReadViewerLocation).ToList();

        return new ProjectViewers(period.Key, buckets.Sum(b => b.Views), unique, returning, buckets, locations);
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
