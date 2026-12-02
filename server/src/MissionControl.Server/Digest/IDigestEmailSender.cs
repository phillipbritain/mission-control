namespace MissionControl.Server.Digest;

public interface IDigestEmailSender
{
    Task SendAsync(FormattedDigest digest, CancellationToken cancellationToken);
}
