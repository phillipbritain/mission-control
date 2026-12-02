using Microsoft.Extensions.Options;
using MissionControl.Server.Digest;
using MissionControl.Server.Hosting;
using MissionControl.Server.Projects;
using MissionControl.Server.Status;

var builder = WebApplication.CreateBuilder(args);

builder.AddProjects();
builder.AddStatusSources();
builder.AddDigest();
builder.Services.AddHealthChecks();

var app = builder.Build();

if (args.Contains("--digest", StringComparer.OrdinalIgnoreCase))
{
    var dryRun = args.Contains("--dry-run", StringComparer.OrdinalIgnoreCase);
    await app.Services.GetRequiredService<DigestRunner>().RunAsync(dryRun, CancellationToken.None);
    return;
}

// No sign-in code here: Container Apps' built-in sign-in turns away anyone but the owner before a
// request reaches the app (ADR-0001).
app.MapHealthChecks("/health");
app.UseBrowserApp();

// The projects, in projects.json's order.
app.MapGet("/api/projects", (IOptions<List<Project>> projects) => projects.Value);

// Each project's status page, read from its sources when asked (ADR-0001).
app.MapStatus();

app.Run();

/// <summary>Exposed so tests can start the server with WebApplicationFactory.</summary>
public partial class Program;
