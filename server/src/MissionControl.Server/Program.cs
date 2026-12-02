using Microsoft.Extensions.Options;
using MissionControl.Server.Hosting;
using MissionControl.Server.Projects;

var builder = WebApplication.CreateBuilder(args);

builder.AddProjects();
builder.Services.AddHealthChecks();

var app = builder.Build();

// No sign-in code here: Container Apps' built-in sign-in turns away anyone but the owner before a
// request reaches the app (ADR-0001).
app.MapHealthChecks("/health");
app.UseBrowserApp();

// The projects, in projects.json's order.
app.MapGet("/api/projects", (IOptions<List<Project>> projects) => projects.Value);

app.Run();

/// <summary>Exposed so tests can start the server with WebApplicationFactory.</summary>
public partial class Program;
