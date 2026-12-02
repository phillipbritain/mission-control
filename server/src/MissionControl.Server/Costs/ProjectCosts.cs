namespace MissionControl.Server.Costs;

/// <summary>A project's Azure costs for the current calendar month: actual spend and month-end estimate.</summary>
public sealed record ProjectCosts(
    decimal MonthToDate,
    decimal EstimatedMonth,
    string Currency,
    string EstimateSource,
    DateOnly PeriodStart,
    DateOnly PeriodEnd);
