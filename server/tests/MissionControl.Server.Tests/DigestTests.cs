using MissionControl.Server.Costs;
using MissionControl.Server.Digest;
using MissionControl.Server.Packages;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;
using MissionControl.Server.Usage;

namespace MissionControl.Server.Tests;

public sealed class DigestTests
{
    private static readonly Project ScoreMap = new(
        "ScoreMap",
        "phillipbritain/ScoreMap",
        new Uri("https://scoremap.example.com"),
        "scoremap-rg",
        "scoremap",
        "scoremap-insights");

    [Fact]
    public void Formats_every_section_and_links_into_mission_control()
    {
        var report = new DigestReport(
            new DateTimeOffset(2026, 12, 7, 13, 0, 0, TimeSpan.Zero),
            new Uri("https://mc.example.com"),
            [
                new ProjectDigest(
                    ScoreMap,
                    SectionResult<SiteStatus>.Ok(new SiteStatus(true, 200, null,
                        new Revision("scoremap--rev1", "ghcr.io/phillipbritain/scoremap:abc", "Running", "Healthy", null))),
                    SectionResult<IReadOnlyList<ProjectException>>.Ok([
                        new ProjectException("p1", "System.TimeoutException", "ESPN timed out", 4,
                            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, Crash: true),
                        new ProjectException("p2", "System.InvalidOperationException", "Minor", 2,
                            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, Crash: false),
                    ]),
                    SectionResult<ProjectUsage>.Ok(new ProjectUsage(
                        7,
                        new MetricSummary(0.05, 0.12, 0.25),
                        new MetricSummary(120, 210, 512),
                        new ReplicaSummary(1.0, 1.0, 1, 1),
                        new TelemetryUsage(0.08, 5.0, 0.15, [
                            new DailyTelemetry(new DateOnly(2026, 12, 6), 0.03, 20.0),
                            new DailyTelemetry(new DateOnly(2026, 12, 7), 0.06, 40.0),
                        ], 0.06, 40.0),
                        [])),
                    SectionResult<ProjectCosts>.Ok(new ProjectCosts(0.42m, 2.68m, "USD", "Azure forecast",
                        new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31))),
                    SectionResult<WeeklyPageViews>.Ok(new WeeklyPageViews(145, 32)),
                    SectionResult<ProjectPackages>.Ok(new ProjectPackages(
                        [new DependabotPullRequest(10, "Bump vite", new Uri("https://github.com/phillipbritain/ScoreMap/pull/10"), DateTimeOffset.UnixEpoch)],
                        [new SecurityAlert(5, "lodash", "npm", "high", "Prototype pollution", new Uri("https://github.com/phillipbritain/ScoreMap/security/dependabot/5"), DateTimeOffset.UnixEpoch)]))),
            ]);

        var formatted = DigestFormatter.Format(report);

        Assert.Contains("Mission Control", formatted.Subject);
        Assert.Contains("2026-12-07", formatted.Subject);

        // Links into Mission Control
        Assert.Contains("https://mc.example.com/projects/ScoreMap", formatted.PlainText);
        Assert.Contains("href=\"https://mc.example.com/projects/ScoreMap\"", formatted.Html);

        // Status & crashes
        Assert.Contains("Up (200)", formatted.PlainText);
        Assert.Contains("1 crash", formatted.PlainText);
        Assert.Contains("System.TimeoutException", formatted.PlainText);

        // Resource usage & daily telemetry cap
        Assert.Contains("0.050 cores avg", formatted.PlainText);
        Assert.Contains("120 MiB avg", formatted.PlainText);
        Assert.Contains("0.08 GB / 5 GB free", formatted.PlainText);
        Assert.Contains("2026-12-07: 0.06 GB (40.0% of cap)", formatted.PlainText);

        // Costs
        Assert.Contains("$0.42", formatted.PlainText);
        Assert.Contains("$2.68", formatted.PlainText);

        // Page views
        Assert.Contains("145 views", formatted.PlainText);
        Assert.Contains("32 unique", formatted.PlainText);

        // Packages
        Assert.Contains("1 open security alert", formatted.PlainText);
        Assert.Contains("1 outdated package PR", formatted.PlainText);
    }

    [Fact]
    public async Task Collector_keeps_other_sections_when_one_source_fails()
    {
        var collector = new DigestCollector(
            new FakeSite(),
            new FailingTelemetry(),
            new FakeUsage(),
            new FakeCosts(),
            new FakePackages(),
            new DigestOptions(null, null, null, "https://mc.example.com"));

        var report = await collector.CollectAsync([ScoreMap], TestContext.Current.CancellationToken);

        var project = Assert.Single(report.Projects);
        Assert.True(project.Site.Succeeded);
        Assert.False(project.Exceptions.Succeeded);
        Assert.Contains("Telemetry down", project.Exceptions.Error);
        Assert.False(project.PageViews.Succeeded);
        Assert.True(project.Usage.Succeeded);
        Assert.True(project.Costs.Succeeded);
        Assert.True(project.Packages.Succeeded);
    }

    private sealed class FakeSite : ISiteSource
    {
        public Task<SiteStatus> GetAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult(new SiteStatus(true, 200, null, null));
    }

    private sealed class FailingTelemetry : ITelemetrySource
    {
        public Task<IReadOnlyList<ProjectException>> GetExceptionsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromException<IReadOnlyList<ProjectException>>(new HttpRequestException("Telemetry down"));
        public Task<IReadOnlyList<LogLine>> SearchLogsAsync(Project project, LogSearch search, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LogLine>>([]);
        public Task<WeeklyPageViews> GetWeeklyPageViewsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromException<WeeklyPageViews>(new HttpRequestException("Telemetry down"));
        public Task<ProjectViewers> GetViewersAsync(Project project, ViewerPeriod period, CancellationToken cancellationToken) =>
            Task.FromException<ProjectViewers>(new HttpRequestException("Telemetry down"));
    }

    private sealed class FakeUsage : IUsageSource
    {
        public Task<ProjectUsage> GetAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult(new ProjectUsage(7, null, null, null, null, []));
    }

    private sealed class FakeCosts : ICostsSource
    {
        public Task<ProjectCosts> GetAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult(new ProjectCosts(0m, 0m, "USD", "Linear projection", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)));
    }

    private sealed class FakePackages : IPackagesSource
    {
        public Task<ProjectPackages> GetAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult(new ProjectPackages([], []));
    }
}
