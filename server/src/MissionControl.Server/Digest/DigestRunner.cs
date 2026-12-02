using Microsoft.Extensions.Options;
using MissionControl.Server.Projects;

namespace MissionControl.Server.Digest;

/// <summary>Runs the weekly digest once: collects every project's numbers, formats, and emails (or prints on dry run).</summary>
internal sealed class DigestRunner(
    IOptions<List<Project>> projects,
    DigestCollector collector,
    IDigestEmailSender sender,
    ILogger<DigestRunner> logger)
{
    public async Task RunAsync(bool dryRun, CancellationToken cancellationToken)
    {
        logger.LogInformation("Collecting weekly digest for {Count} project(s)", projects.Value.Count);
        var report = await collector.CollectAsync(projects.Value, cancellationToken);
        var formatted = DigestFormatter.Format(report);

        if (dryRun)
        {
            Console.WriteLine(formatted.Subject);
            Console.WriteLine();
            Console.WriteLine(formatted.PlainText);
            return;
        }

        await sender.SendAsync(formatted, cancellationToken);
        logger.LogInformation("Weekly digest sent: {Subject}", formatted.Subject);
    }
}

internal static class DigestServiceExtensions
{
    public static void AddDigest(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        builder.Services.AddSingleton(new DigestOptions(
            configuration["Digest:EmailEndpoint"],
            configuration["Digest:SenderAddress"],
            configuration["Digest:RecipientAddress"],
            configuration["Digest:MissionControlUrl"]));
        builder.Services.AddSingleton<DigestCollector>();
        builder.Services.AddSingleton<IDigestEmailSender, AzureEmailDigestSender>();
        builder.Services.AddSingleton<DigestRunner>();
    }
}
