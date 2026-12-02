using System.Net.Http.Headers;
using System.Text.Json;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;

namespace MissionControl.Server.Packages;

/// <summary>
/// Reads Dependabot's pull requests and alerts through GitHub's REST API, with the read-only token
/// (docs/deploy.md, "Secrets"). Alerts need the token; without one this throws <see cref="MissionControl.Server.Status.SourceNotSetUpException"/>.
/// </summary>
internal sealed class GitHubPackagesSource(HttpClient http, GitHubOptions options) : IPackagesSource
{
    private const string Dependabot = "dependabot[bot]";

    public async Task<ProjectPackages> GetAsync(Project project, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Token))
            throw new SourceNotSetUpException("No GitHub token is set (GitHub__Token); see docs/deploy.md, \"Secrets\"");

        var pulls = GetAsync($"repos/{project.GitHubRepository}/pulls?state=open&per_page=100", cancellationToken);
        var alerts = GetAsync($"repos/{project.GitHubRepository}/dependabot/alerts?state=open&per_page=100", cancellationToken);

        using var pullsJson = await pulls;
        using var alertsJson = await alerts;
        return new ProjectPackages(ReadPullRequests(pullsJson.RootElement), ReadAlerts(alertsJson.RootElement));
    }

    internal static List<DependabotPullRequest> ReadPullRequests(JsonElement pulls) =>
        pulls.EnumerateArray()
            .Where(pull => pull.GetProperty("user").GetProperty("login").GetString() == Dependabot)
            .Select(pull => new DependabotPullRequest(
                pull.GetProperty("number").GetInt32(),
                pull.GetProperty("title").GetString() ?? "",
                new Uri(pull.GetProperty("html_url").GetString()!),
                pull.GetProperty("created_at").GetDateTimeOffset()))
            .ToList();

    internal static List<SecurityAlert> ReadAlerts(JsonElement alerts) =>
        alerts.EnumerateArray()
            .Select(alert =>
            {
                var package = alert.GetProperty("dependency").GetProperty("package");
                var advisory = alert.GetProperty("security_advisory");
                return new SecurityAlert(
                    alert.GetProperty("number").GetInt32(),
                    package.GetProperty("name").GetString() ?? "",
                    package.GetProperty("ecosystem").GetString() ?? "",
                    advisory.GetProperty("severity").GetString() ?? "",
                    advisory.GetProperty("summary").GetString() ?? "",
                    new Uri(alert.GetProperty("html_url").GetString()!),
                    alert.GetProperty("created_at").GetDateTimeOffset());
            })
            .OrderBy(alert => SeverityRank(alert.Severity))
            .ThenByDescending(alert => alert.CreatedAt)
            .ToList();

    private static int SeverityRank(string severity) => severity switch
    {
        "critical" => 0,
        "high" => 1,
        "medium" => 2,
        "low" => 3,
        _ => 4,
    };

    private async Task<JsonDocument> GetAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Token);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"GitHub answered {(int)response.StatusCode} {response.ReasonPhrase} for {path}",
                null, response.StatusCode);
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
    }
}

/// <summary>The GitHub token, from Key Vault on Azure (docs/deploy.md) or user secrets on a local run.</summary>
public sealed record GitHubOptions(string? Token);
