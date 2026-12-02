using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MissionControl.Server.Costs;
using MissionControl.Server.Packages;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;
using MissionControl.Server.Usage;

namespace MissionControl.Server.Tests;

public sealed class StatusEndpointsTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly FakeTelemetry _telemetry = new();
    private readonly FakePackages _packages = new();
    private readonly FakeUsage _usage = new();
    private readonly FakeCosts _costs = new();

    private HttpClient Client() => factory.WithWebHostBuilder(host => host.ConfigureTestServices(services =>
    {
        services.AddSingleton<ITelemetrySource>(_telemetry);
        services.AddSingleton<IPackagesSource>(_packages);
        services.AddSingleton<IUsageSource>(_usage);
        services.AddSingleton<ICostsSource>(_costs);
    })).CreateClient();

    [Fact]
    public async Task Answers_not_found_for_a_project_not_in_projects_json()
    {
        var response = await Client().GetAsync("/api/projects/Nope/exceptions", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Finds_the_project_whatever_the_case_of_its_name()
    {
        _telemetry.Exceptions = [new ProjectException("p1", "System.Exception", "Boom", 3, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, Crash: true)];

        var exceptions = await Client().GetFromJsonAsync<List<ProjectException>>("/api/projects/scoremap/exceptions", TestContext.Current.CancellationToken);

        Assert.Equal("ScoreMap", _telemetry.AskedFor?.Name);
        Assert.True(Assert.Single(exceptions!).Crash);
    }

    [Fact]
    public async Task Passes_the_log_search_on()
    {
        await Client().GetAsync("/api/projects/ScoreMap/logs?search=%20categorization%20&severity=2&range=7d", TestContext.Current.CancellationToken);

        Assert.Equal(new LogSearch("categorization", 2, TimeSpan.FromDays(7)), _telemetry.Searched);
    }

    [Theory]
    [InlineData("range=1y")]
    [InlineData("severity=5")]
    public async Task Refuses_a_log_search_the_page_does_not_offer(string query)
    {
        var response = await Client().GetAsync($"/api/projects/ScoreMap/logs?{query}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(_telemetry.Searched);
    }

    [Fact]
    public async Task Says_what_went_wrong_when_a_source_is_not_set_up()
    {
        _packages.Failure = new SourceNotSetUpException("No GitHub token is set");

        var response = await Client().GetAsync("/api/projects/ScoreMap/packages", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal("No GitHub token is set", problem?.Detail);
    }

    [Fact]
    public async Task Passes_the_viewers_period_on_and_returns_viewer_numbers()
    {
        _telemetry.Viewers = new ProjectViewers("30d", 120, 40, 12,
            [new PageViewBucket(DateTimeOffset.UnixEpoch, 120)],
            [new ViewerLocation("Austin", "Texas", "United States", 120, -97.74, 30.27)]);

        var viewers = await Client().GetFromJsonAsync<ProjectViewers>("/api/projects/ScoreMap/viewers?period=30d", TestContext.Current.CancellationToken);

        Assert.Equal("30d", _telemetry.ViewersPeriod?.Key);
        Assert.Equal(120, viewers?.TotalViews);
        Assert.Equal(40, viewers?.UniqueViewers);
        Assert.Equal(12, viewers?.ReturningViewers);
    }

    [Fact]
    public async Task Defaults_viewers_period_to_seven_days()
    {
        await Client().GetAsync("/api/projects/ScoreMap/viewers", TestContext.Current.CancellationToken);

        Assert.Equal("7d", _telemetry.ViewersPeriod?.Key);
    }

    [Fact]
    public async Task Refuses_a_viewers_period_the_page_does_not_offer()
    {
        var response = await Client().GetAsync("/api/projects/ScoreMap/viewers?period=1y", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(_telemetry.ViewersPeriod);
    }

    [Fact]
    public async Task Serves_usage_and_costs_for_a_project()
    {
        _usage.Result = new ProjectUsage(7, new MetricSummary(0.05, 0.12, 0.25), new MetricSummary(120, 200, 512),
            new ReplicaSummary(1, 1, 1, 1), new TelemetryUsage(0.08, 5.0, 0.15, [], 0.02, 13.3), []);
        _costs.Result = new ProjectCosts(0.42m, 2.68m, "USD", "Azure forecast", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        var usage = await Client().GetFromJsonAsync<ProjectUsage>("/api/projects/ScoreMap/usage", TestContext.Current.CancellationToken);
        var costs = await Client().GetFromJsonAsync<ProjectCosts>("/api/projects/ScoreMap/costs", TestContext.Current.CancellationToken);

        Assert.Equal(0.25, usage?.Cpu?.Limit);
        Assert.Equal(2.68m, costs?.EstimatedMonth);
    }

    private sealed class FakeUsage : IUsageSource
    {
        public ProjectUsage Result { get; set; } = new(7, null, null, null, null, []);
        public Task<ProjectUsage> GetAsync(Project project, CancellationToken cancellationToken) => Task.FromResult(Result);
    }

    private sealed class FakeCosts : ICostsSource
    {
        public ProjectCosts Result { get; set; } = new(0m, 0m, "USD", "Linear projection", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
        public Task<ProjectCosts> GetAsync(Project project, CancellationToken cancellationToken) => Task.FromResult(Result);
    }

    private sealed class FakeTelemetry : ITelemetrySource
    {
        public IReadOnlyList<ProjectException> Exceptions { get; set; } = [];
        public ProjectViewers Viewers { get; set; } = new("7d", 0, 0, 0, [], []);
        public Project? AskedFor { get; private set; }
        public LogSearch? Searched { get; private set; }
        public ViewerPeriod? ViewersPeriod { get; private set; }

        public Task<IReadOnlyList<ProjectException>> GetExceptionsAsync(Project project, CancellationToken cancellationToken)
        {
            AskedFor = project;
            return Task.FromResult(Exceptions);
        }

        public Task<IReadOnlyList<LogLine>> SearchLogsAsync(Project project, LogSearch search, CancellationToken cancellationToken)
        {
            Searched = search;
            return Task.FromResult<IReadOnlyList<LogLine>>([]);
        }

        public Task<ProjectViewers> GetViewersAsync(Project project, ViewerPeriod period, CancellationToken cancellationToken)
        {
            AskedFor = project;
            ViewersPeriod = period;
            return Task.FromResult(Viewers);
        }

        public Task<WeeklyPageViews> GetWeeklyPageViewsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult(new WeeklyPageViews(0, 0));
    }

    private sealed class FakePackages : IPackagesSource
    {
        public Exception? Failure { get; set; }

        public Task<ProjectPackages> GetAsync(Project project, CancellationToken cancellationToken) =>
            Failure is null ? Task.FromResult(new ProjectPackages([], [])) : Task.FromException<ProjectPackages>(Failure);
    }
}

public sealed class AzureErrorTests
{
    [Fact]
    public void Describes_an_Azure_error_in_one_line()
    {
        var error = new Azure.RequestFailedException(404, "The application could not be found\nStatus: 404 (Not Found)\n\nHeaders:\nDate: today",
            "ApplicationNotFoundError", null);

        Assert.Equal("The application could not be found (404 ApplicationNotFoundError)", MissionControl.Server.Status.StatusEndpoints.Describe(error));
    }
}
