using MissionControl.Server.Status;

namespace MissionControl.Server.Digest;

/// <summary>
/// Settings for the weekly digest job (docs/deploy.md): the Azure Communication Services endpoint,
/// sender and recipient addresses, and Mission Control's public URL for links inside the email.
/// </summary>
public sealed record DigestOptions(
    string? EmailEndpoint,
    string? SenderAddress,
    string? RecipientAddress,
    string? MissionControlUrl)
{
    public Uri RequireEmailEndpoint() => string.IsNullOrWhiteSpace(EmailEndpoint)
        ? throw new SourceNotSetUpException("No digest email endpoint is set (Digest__EmailEndpoint)")
        : new Uri(EmailEndpoint);

    public string RequireSenderAddress() => string.IsNullOrWhiteSpace(SenderAddress)
        ? throw new SourceNotSetUpException("No digest sender address is set (Digest__SenderAddress)")
        : SenderAddress;

    public string RequireRecipientAddress() => string.IsNullOrWhiteSpace(RecipientAddress)
        ? throw new SourceNotSetUpException("No digest recipient address is set (Digest__RecipientAddress)")
        : RecipientAddress;

    public Uri? TryMissionControlUrl() =>
        !string.IsNullOrWhiteSpace(MissionControlUrl) && Uri.TryCreate(MissionControlUrl, UriKind.Absolute, out var uri)
            ? uri
            : null;
}
