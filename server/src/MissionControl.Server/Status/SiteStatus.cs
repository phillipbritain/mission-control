namespace MissionControl.Server.Status;

/// <summary>Whether a project's site answers, and the revision its Container App serves.</summary>
/// <param name="Up">The site answered with a success status.</param>
/// <param name="HttpStatus">What it answered, if it answered at all.</param>
/// <param name="Problem">Why it isn't up, or why the revision couldn't be read.</param>
/// <param name="Revision">The revision serving the site, if it could be read.</param>
public sealed record SiteStatus(bool Up, int? HttpStatus, string? Problem, Revision? Revision);

/// <summary>A Container App revision, as Azure reports it.</summary>
public sealed record Revision(string Name, string? Image, string? RunningState, string? HealthState, DateTimeOffset? CreatedOn);
