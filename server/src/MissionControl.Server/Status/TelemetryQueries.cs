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
    public const int MostLogLines = 200;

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

    public static WeeklyPageViews ReadWeeklyPageViews(LogsTableRow row) => new(
        row.GetInt64("Views") ?? 0,
        row.GetInt64("UniqueViewers") ?? 0);
}
