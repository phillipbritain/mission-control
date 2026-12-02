using MissionControl.Server.Costs;
using MissionControl.Server.Packages;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;
using MissionControl.Server.Usage;

namespace MissionControl.Server.Digest;

public sealed record DigestReport(
    DateTimeOffset GeneratedAt,
    Uri? MissionControlUrl,
    IReadOnlyList<ProjectDigest> Projects);

public sealed record ProjectDigest(
    Project Project,
    SectionResult<SiteStatus> Site,
    SectionResult<IReadOnlyList<ProjectException>> Exceptions,
    SectionResult<ProjectUsage> Usage,
    SectionResult<ProjectCosts> Costs,
    SectionResult<WeeklyPageViews> PageViews,
    SectionResult<ProjectPackages> Packages);

public sealed record SectionResult<T>(T? Value, string? Error)
{
    public bool Succeeded => Error is null && Value is not null;

    public static SectionResult<T> Ok(T value) => new(value, null);
    public static SectionResult<T> Fail(string error) => new(default, error);
}

public sealed record FormattedDigest(string Subject, string PlainText, string Html);
