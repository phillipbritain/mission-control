using System.Net;
using System.Text;
using MissionControl.Server.Packages;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;

namespace MissionControl.Server.Tests;

public sealed class GitHubPackagesSourceTests
{
    private static readonly Project ScoreMap = new("ScoreMap", "phillipbritain/ScoreMap", new Uri("https://scoremap.example"),
        "scoremap-rg", "scoremap", "scoremap-insights");

    private const string Pulls = """
        [
          { "number": 7, "title": "Bump vite from 8.3.8 to 8.4.0", "html_url": "https://github.com/o/r/pull/7",
            "created_at": "2026-11-30T08:00:00Z", "user": { "login": "dependabot[bot]" } },
          { "number": 8, "title": "Add event links", "html_url": "https://github.com/o/r/pull/8",
            "created_at": "2026-11-30T09:00:00Z", "user": { "login": "phillipbritain" } }
        ]
        """;

    private const string Alerts = """
        [
          { "number": 1, "html_url": "https://github.com/o/r/security/dependabot/1", "created_at": "2026-11-01T00:00:00Z",
            "dependency": { "package": { "name": "esbuild", "ecosystem": "npm" } },
            "security_advisory": { "severity": "medium", "summary": "Dev server reads any file" } },
          { "number": 2, "html_url": "https://github.com/o/r/security/dependabot/2", "created_at": "2026-10-01T00:00:00Z",
            "dependency": { "package": { "name": "System.Text.Json", "ecosystem": "nuget" } },
            "security_advisory": { "severity": "critical", "summary": "Denial of service" } }
        ]
        """;

    [Fact]
    public async Task Lists_only_Dependabots_pull_requests_and_the_most_severe_alerts_first()
    {
        var github = new FakeGitHub();

        var packages = await Source(github, "token").GetAsync(ScoreMap, TestContext.Current.CancellationToken);

        Assert.Equal(7, Assert.Single(packages.PullRequests).Number);
        Assert.Equal(["System.Text.Json", "esbuild"], packages.SecurityAlerts.Select(alert => alert.Package));
        Assert.All(github.Requests, request => Assert.Equal("Bearer token", request.Headers.Authorization?.ToString()));
        Assert.Contains(github.Requests, request => request.RequestUri!.AbsolutePath == "/repos/phillipbritain/ScoreMap/dependabot/alerts");
    }

    [Fact]
    public async Task Asks_GitHub_nothing_without_a_token()
    {
        var github = new FakeGitHub();

        await Assert.ThrowsAsync<SourceNotSetUpException>(() => Source(github, null).GetAsync(ScoreMap, TestContext.Current.CancellationToken));
        Assert.Empty(github.Requests);
    }

    [Fact]
    public async Task Says_what_GitHub_answered_when_it_refuses()
    {
        var github = new FakeGitHub { Status = HttpStatusCode.Forbidden };

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => Source(github, "token").GetAsync(ScoreMap, TestContext.Current.CancellationToken));
        Assert.Contains("403", error.Message);
    }

    private static GitHubPackagesSource Source(FakeGitHub github, string? token) =>
        new(new HttpClient(github) { BaseAddress = new Uri("https://api.github.com/") }, new GitHubOptions(token));

    private sealed class FakeGitHub : HttpMessageHandler
    {
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requests)
                Requests.Add(request);
            var body = request.RequestUri!.AbsolutePath.EndsWith("/pulls", StringComparison.Ordinal) ? Pulls : Alerts;
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
