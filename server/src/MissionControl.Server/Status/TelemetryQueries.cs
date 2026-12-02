using Azure.Monitor.Query.Logs;
using Azure.Monitor.Query.Logs.Models;

namespace MissionControl.Server.Status;

/// <summary>
/// The Kusto queries on a project's Application Insights, with its workspace's table names, and
/// the reading of their rows.
/// </summary>
internal static class TelemetryQueries
{
    public static readonly TimeSpan ExceptionsRange = TimeSpan.FromDays(7);
    public const int MostLogLines = 200;

    public const string Exceptions = """
        AppExceptions
        | summarize Count = count(), FirstSeen = min(TimeGenerated), LastSeen = max(TimeGenerated),
            Message = take_any(OuterMessage), Crash = max(SeverityLevel) >= 4 by ProblemId, ExceptionType
        | order by LastSeen desc
        | take 50
        """;

    /// <summary>The log search, with the search text quoted as a Kusto string so it can't change the query.</summary>
    public static string Logs(LogSearch search)
    {
        var text = search.Text.Length == 0 ? "" : LogsQueryClient.CreateQuery($"\n| where Message contains {search.Text}");
        return $"""
            AppTraces
            | where SeverityLevel >= {search.MinimumSeverity}{text}
            | project TimeGenerated, SeverityLevel, Category = tostring(Properties.CategoryName), Message
            | order by TimeGenerated desc
            | take {MostLogLines}
            """;
    }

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
}
