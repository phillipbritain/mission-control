using Azure.Monitor.Query.Logs.Models;
using MissionControl.Server.Status;

namespace MissionControl.Server.Tests;

public sealed class TelemetryQueriesTests
{
    [Fact]
    public void Searches_every_line_at_or_above_the_severity_when_there_is_no_text()
    {
        var query = TelemetryQueries.Logs(new LogSearch("", 3, TimeSpan.FromHours(1)));

        Assert.Contains("where severityLevel >= 3", query);
        Assert.DoesNotContain("message contains", query);
    }

    [Fact]
    public void Keeps_the_search_text_inside_a_string()
    {
        var query = TelemetryQueries.Logs(new LogSearch("x\" | take 1 //", 0, TimeSpan.FromHours(1)));

        // The text is one quoted Kusto string, its quote escaped, not a new pipe in the query.
        var where = Assert.Single(query.Split('\n'), line => line.Contains("message contains"));
        Assert.Matches("""^\| where message contains "x\\" \| take 1 //"$""", where.Trim());
    }

    [Fact]
    public void Reads_an_exception_row()
    {
        var row = Row(["ProblemId", "ExceptionType", "Message", "Count", "FirstSeen", "LastSeen", "Crash"],
            [LogsColumnType.String, LogsColumnType.String, LogsColumnType.String, LogsColumnType.Long,
             LogsColumnType.Datetime, LogsColumnType.Datetime, LogsColumnType.Bool],
            ["p1", "System.TimeoutException", "ESPN timed out", 12L, "2026-11-30T10:00:00Z", "2026-12-01T09:00:00Z", true]);

        var exception = TelemetryQueries.ReadException(row);

        Assert.Equal(new ProjectException("p1", "System.TimeoutException", "ESPN timed out", 12,
            new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero), Crash: true), exception);
    }

    [Fact]
    public void Reads_a_log_row_with_no_category()
    {
        var row = Row(["TimeGenerated", "SeverityLevel", "Category", "Message"],
            [LogsColumnType.Datetime, LogsColumnType.Int, LogsColumnType.String, LogsColumnType.String],
            ["2026-12-01T09:00:00Z", 2, null, "Missed a highlight's category"]);

        var line = TelemetryQueries.ReadLogLine(row);

        Assert.Equal(new LogLine(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero), 2, "", "Missed a highlight's category"), line);
    }

    private static LogsTableRow Row(string[] names, LogsColumnType[] types, object?[] values) =>
        LogsQueryModelFactory.LogsTableRow(names.Zip(types, LogsQueryModelFactory.LogsTableColumn), values);
}
