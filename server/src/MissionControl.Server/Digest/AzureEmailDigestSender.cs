using Azure;
using Azure.Communication.Email;
using Azure.Core;

namespace MissionControl.Server.Digest;

/// <summary>Sends the weekly digest through Azure Communication Services Email using managed identity.</summary>
internal sealed class AzureEmailDigestSender(TokenCredential credential, DigestOptions options) : IDigestEmailSender
{
    public async Task SendAsync(FormattedDigest digest, CancellationToken cancellationToken)
    {
        var endpoint = options.RequireEmailEndpoint();
        var sender = options.RequireSenderAddress();
        var recipient = options.RequireRecipientAddress();

        var client = new EmailClient(endpoint, credential);
        var content = new EmailContent(digest.Subject)
        {
            PlainText = digest.PlainText,
            Html = digest.Html,
        };
        var message = new EmailMessage(sender, recipient, content);
        await client.SendAsync(WaitUntil.Completed, message, cancellationToken);
    }
}
