using Azure;
using MissionControl.Server.Costs;
using MissionControl.Server.Packages;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;
using MissionControl.Server.Usage;

namespace MissionControl.Server.Digest;

/// <summary>Reads every section of the weekly digest for every configured project.</summary>
internal sealed class DigestCollector(
    ISiteSource site,
    ITelemetrySource telemetry,
    IUsageSource usage,
    ICostsSource costs,
    IPackagesSource packages,
    DigestOptions options,
    TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public async Task<DigestReport> CollectAsync(IReadOnlyList<Project> projects, CancellationToken cancellationToken)
    {
        var results = await Task.WhenAll(projects.Select(project => CollectProjectAsync(project, cancellationToken)));
        return new DigestReport(_clock.GetUtcNow(), options.TryMissionControlUrl(), results);
    }

    private async Task<ProjectDigest> CollectProjectAsync(Project project, CancellationToken cancellationToken)
    {
        var siteTask = ReadAsync(() => site.GetAsync(project, cancellationToken));
        var exceptionsTask = ReadAsync(() => telemetry.GetExceptionsAsync(project, cancellationToken));
        var usageTask = ReadAsync(() => usage.GetAsync(project, cancellationToken));
        var costsTask = ReadAsync(() => costs.GetAsync(project, cancellationToken));
        var pageViewsTask = ReadAsync(() => telemetry.GetWeeklyPageViewsAsync(project, cancellationToken));
        var packagesTask = ReadAsync(() => packages.GetAsync(project, cancellationToken));

        await Task.WhenAll(siteTask, exceptionsTask, usageTask, costsTask, pageViewsTask, packagesTask);
        return new ProjectDigest(
            project,
            await siteTask,
            await exceptionsTask,
            await usageTask,
            await costsTask,
            await pageViewsTask,
            await packagesTask);
    }

    private static async Task<SectionResult<T>> ReadAsync<T>(Func<Task<T>> read)
    {
        try
        {
            return SectionResult<T>.Ok(await read());
        }
        catch (RequestFailedException error)
        {
            return SectionResult<T>.Fail(StatusEndpoints.Describe(error));
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return SectionResult<T>.Fail(error.Message);
        }
    }
}
