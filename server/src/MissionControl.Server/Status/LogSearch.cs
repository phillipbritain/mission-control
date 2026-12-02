namespace MissionControl.Server.Status;

/// <summary>What to look for in a project's logs.</summary>
/// <param name="Text">Text the line must contain, case ignored; empty for any line.</param>
/// <param name="MinimumSeverity">The least severe level to show, 0 Verbose to 4 Critical.</param>
/// <param name="Range">How far back to look.</param>
public sealed record LogSearch(string Text, int MinimumSeverity, TimeSpan Range)
{
    /// <summary>The time ranges the page offers, by their names in the address.</summary>
    public static readonly IReadOnlyDictionary<string, TimeSpan> Ranges = new Dictionary<string, TimeSpan>
    {
        ["1h"] = TimeSpan.FromHours(1),
        ["24h"] = TimeSpan.FromHours(24),
        ["7d"] = TimeSpan.FromDays(7),
        ["30d"] = TimeSpan.FromDays(30),
    };

    /// <summary>The search the page asked for, or null with the reason when it asked for something else.</summary>
    public static LogSearch? Parse(string? text, int? severity, string? range, out string? problem)
    {
        problem = null;
        if (severity is < 0 or > 4)
        {
            problem = "Severity must be 0 (Verbose) to 4 (Critical)";
            return null;
        }
        if (!Ranges.TryGetValue(range ?? "24h", out var span))
        {
            problem = $"Range must be one of {string.Join(", ", Ranges.Keys)}";
            return null;
        }
        return new LogSearch(text?.Trim() ?? "", severity ?? 0, span);
    }
}
