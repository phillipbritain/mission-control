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

    [Theory]
    [InlineData("24h", "1h")]
    [InlineData("7d", "1d")]
    [InlineData("30d", "1d")]
    public void Bins_page_views_by_hour_for_a_day_and_by_day_for_longer_periods(string key, string expectedBucket)
    {
        var period = ViewerPeriod.Parse(key, out var problem);

        Assert.Null(problem);
        Assert.NotNull(period);
        var query = TelemetryQueries.PageViews(period);
        Assert.Contains($"bin(timestamp, {expectedBucket})", query);
        Assert.Contains("sum(itemCount)", query);
    }

    [Fact]
    public void Counts_unique_and_returning_viewers_only_when_user_id_is_present()
    {
        var period = ViewerPeriod.Parse("7d", out _)!;

        var query = TelemetryQueries.UniqueAndReturningViewers(period);

        Assert.Contains("isnotempty(user_Id)", query);
        Assert.Contains("ago(7d)", query);
    }

    [Fact]
    public void Reads_a_page_view_bucket_row()
    {
        var row = Row(["Bucket", "Views"],
            [LogsColumnType.Datetime, LogsColumnType.Long],
            ["2026-12-01T00:00:00Z", 42L]);

        var bucket = TelemetryQueries.ReadPageViewBucket(row);

        Assert.Equal(new PageViewBucket(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), 42), bucket);
    }

    [Fact]
    public void Reads_unique_and_returning_viewer_counts()
    {
        var row = Row(["Unique", "Returning"],
            [LogsColumnType.Long, LogsColumnType.Long],
            [18L, 7L]);

        var (unique, returning) = TelemetryQueries.ReadViewerCounts(row);

        Assert.Equal(18, unique);
        Assert.Equal(7, returning);
    }

    [Fact]
    public void Reads_a_viewer_location_row_with_empty_city()
    {
        var row = Row(["City", "State", "Country", "Views"],
            [LogsColumnType.String, LogsColumnType.String, LogsColumnType.String, LogsColumnType.Long],
            [null, "", "Japan", 9L]);

        var location = TelemetryQueries.ReadViewerLocation(row);

        Assert.Equal("", location.City);
        Assert.Equal("", location.State);
        Assert.Equal("Japan", location.Country);
        Assert.Equal(9, location.Views);
        Assert.NotNull(location.Longitude);
        Assert.NotNull(location.Latitude);
    }

    private static LogsTableRow Row(string[] names, LogsColumnType[] types, object?[] values) =>
        LogsQueryModelFactory.LogsTableRow(names.Zip(types, LogsQueryModelFactory.LogsTableColumn), values);
}
