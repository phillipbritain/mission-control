namespace MissionControl.Server.Status;

/// <summary>
/// One kind of exception a project's server threw recently, grouped by App Insights' problem ID.
/// A crash is one logged as Critical: ScoreMap logs its unhandled exceptions so.
/// </summary>
public sealed record ProjectException(
    string ProblemId,
    string ExceptionType,
    string Message,
    long Count,
    DateTimeOffset FirstSeen,
    DateTimeOffset LastSeen,
    bool Crash);
