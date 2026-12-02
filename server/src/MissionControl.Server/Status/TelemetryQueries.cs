using Azure.Monitor.Query.Logs;
using Azure.Monitor.Query.Logs.Models;

namespace MissionControl.Server.Status;

/// <summary>
/// The Kusto queries on a project's Application Insights, and the reading of their rows. A query on
/// the Application Insights resource sees its classic tables (traces, exceptions), not the
/// workspace's (AppTraces, AppExceptions).
/// </summary>
internal static class TelemetryQueries
{
    public static readonly TimeSpan ExceptionsRange = TimeSpan.FromDays(7);
    public static readonly TimeSpan RetentionRange = TimeSpan.FromDays(90);
    public const int MostLogLines = 200;
    public const int MostLocations = 1000;

    /// <summary>The server's exceptions (not the browser's), as ScoreMap's new-exceptions alert counts them.</summary>
    public const string Exceptions = """
        exceptions
        | where client_Type != "Browser"
        | summarize Count = count(), FirstSeen = min(timestamp), LastSeen = max(timestamp),
            Message = take_any(outerMessage), Crash = max(severityLevel) >= 4 by ProblemId = problemId, ExceptionType = type
        | order by LastSeen desc
        | take 50
        """;

    /// <summary>The log search, with the search text quoted as a Kusto string so it can't change the query.</summary>
    public static string Logs(LogSearch search)
    {
        var text = search.Text.Length == 0 ? "" : LogsQueryClient.CreateQuery($"\n| where message contains {search.Text}");
        return $"""
            traces
            | where severityLevel >= {search.MinimumSeverity}{text}
            | project TimeGenerated = timestamp, SeverityLevel = severityLevel, Category = tostring(customDimensions.CategoryName), Message = message
            | order by TimeGenerated desc
            | take {MostLogLines}
            """;
    }

    /// <summary>Page views over time for the chosen period, summing itemCount as App Insights does.</summary>
    public static string PageViews(ViewerPeriod period) => $"""
        pageViews
        | summarize Views = sum(itemCount) by Bucket = bin(timestamp, {period.Bucket})
        | order by Bucket asc
        """;

    /// <summary>
    /// Unique and returning viewers in the chosen period, counting only viewers with a user_Id
    /// (those who accepted cookies). Returning viewers either had multiple sessions in the period
    /// or visited before it.
    /// </summary>
    public static string UniqueAndReturningViewers(ViewerPeriod period) => $"""
        let since = ago({period.Key});
        let periodUsers = pageViews
        | where timestamp >= since and isnotempty(user_Id)
        | summarize Sessions = dcount(session_Id) by user_Id;
        let priorUsers = pageViews
        | where timestamp < since and isnotempty(user_Id)
        | distinct user_Id;
        periodUsers
        | join kind=leftouter priorUsers on user_Id
        | summarize Unique = count(), Returning = countif(Sessions > 1 or isnotempty(user_Id1))
        """;

    /// <summary>Page views grouped by city, state and country for the heat map and location lists.</summary>
    public static readonly string ViewerLocations = $"""
        pageViews
        | summarize Views = sum(itemCount) by City = client_City, State = client_StateOrProvince, Country = client_CountryOrRegion
        | order by Views desc
        | take {MostLocations}
        """;

    /// <summary>Seven-day page view total and unique viewers with a user_Id.</summary>
    public const string WeeklyPageViews = """
        pageViews
        | summarize Views = count(), UniqueViewers = dcountif(user_Id, isnotempty(user_Id))
        """;

    public static ProjectException ReadException(LogsTableRow row) => new(
        row.GetString("ProblemId") ?? "",
        row.GetString("ExceptionType") ?? "",
        row.GetString("Message") ?? "",
        row.GetInt64("Count") ?? 0,
        row.GetDateTimeOffset("FirstSeen") ?? default,
        row.GetDateTimeOffset("LastSeen") ?? default,
        row.GetBoolean("Crash") ?? false);

    public static LogLine ReadLogLine(LogsTableRow row) => new(
        row.GetDateTimeOffset("TimeGenerated") ?? default,
        row.GetInt32("SeverityLevel") ?? 0,
        row.GetString("Category") ?? "",
        row.GetString("Message") ?? "");

    public static PageViewBucket ReadPageViewBucket(LogsTableRow row) => new(
        row.GetDateTimeOffset("Bucket") ?? default,
        row.GetInt64("Views") ?? 0);

    public static (long Unique, long Returning) ReadViewerCounts(LogsTableRow row) => (
        row.GetInt64("Unique") ?? 0,
        row.GetInt64("Returning") ?? 0);

    public static ViewerLocation ReadViewerLocation(LogsTableRow row)
    {
        var city = row.GetString("City") ?? "";
        var state = row.GetString("State") ?? "";
        var country = row.GetString("Country") ?? "";
        var coords = PlaceLocator.Locate(city, country);
        return new ViewerLocation(city, state, country, row.GetInt64("Views") ?? 0, coords?.Longitude, coords?.Latitude);
    }

    public static WeeklyPageViews ReadWeeklyPageViews(LogsTableRow row) => new(
        row.GetInt64("Views") ?? 0,
        row.GetInt64("UniqueViewers") ?? 0);
}
