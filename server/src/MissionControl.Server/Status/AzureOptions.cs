namespace MissionControl.Server.Status;

/// <summary>
/// The Azure subscription holding the projects' resources (README, "Adding a project"), set as
/// Azure__SubscriptionId; without it, reading Azure throws <see cref="SourceNotSetUpException"/>.
/// </summary>
public sealed record AzureOptions(string? SubscriptionId)
{
    public string RequireSubscriptionId() => string.IsNullOrWhiteSpace(SubscriptionId)
        ? throw new SourceNotSetUpException("No Azure subscription is set (Azure__SubscriptionId); see README, \"Run\"")
        : SubscriptionId;
}

/// <summary>A source can't be read because Mission Control's own settings for it are missing.</summary>
public sealed class SourceNotSetUpException(string message) : InvalidOperationException(message);
