namespace MissionControl.Server.Status;

/// <summary>Page views counted in one time bucket (an hour for 24h, a day for 7d and 30d).</summary>
public sealed record PageViewBucket(DateTimeOffset Bucket, long Views);

/// <summary>Page views from one city/state/country, with coordinates when the place is known.</summary>
public sealed record ViewerLocation(
    string City,
    string State,
    string Country,
    long Views,
    double? Longitude,
    double? Latitude);

/// <summary>
/// A project's page views, unique and returning viewers, and viewer locations over a chosen period.
/// Unique and returning counts cover only viewers who accepted cookies.
/// </summary>
public sealed record ProjectViewers(
    string Period,
    long TotalViews,
    long UniqueViewers,
    long ReturningViewers,
    IReadOnlyList<PageViewBucket> PageViews,
    IReadOnlyList<ViewerLocation> Locations);

/// <summary>How far back to read viewer numbers, and how finely to bucket page views over time.</summary>
public sealed record ViewerPeriod(string Key, TimeSpan Range, string Bucket)
{
    /// <summary>The periods the page offers, by their names in the address.</summary>
    public static readonly IReadOnlyDictionary<string, ViewerPeriod> Periods = new Dictionary<string, ViewerPeriod>
    {
        ["24h"] = new("24h", TimeSpan.FromHours(24), "1h"),
        ["7d"] = new("7d", TimeSpan.FromDays(7), "1d"),
        ["30d"] = new("30d", TimeSpan.FromDays(30), "1d"),
    };

    /// <summary>The period the page asked for (defaulting to 7d), or null with the reason when invalid.</summary>
    public static ViewerPeriod? Parse(string? period, out string? problem)
    {
        problem = null;
        if (Periods.TryGetValue(period ?? "7d", out var found))
            return found;

        problem = $"Period must be one of {string.Join(", ", Periods.Keys)}";
        return null;
    }
}
