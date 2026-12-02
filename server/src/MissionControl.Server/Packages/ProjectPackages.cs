namespace MissionControl.Server.Packages;

/// <summary>
/// A project's packages as GitHub sees them: Dependabot's open pull requests (one per outdated
/// package, or group of them) and the open security alerts.
/// </summary>
public sealed record ProjectPackages(IReadOnlyList<DependabotPullRequest> PullRequests, IReadOnlyList<SecurityAlert> SecurityAlerts);

public sealed record DependabotPullRequest(int Number, string Title, Uri Url, DateTimeOffset CreatedAt);

/// <param name="Severity">GitHub's: low, medium, high or critical.</param>
public sealed record SecurityAlert(int Number, string Package, string Ecosystem, string Severity, string Summary, Uri Url, DateTimeOffset CreatedAt);
