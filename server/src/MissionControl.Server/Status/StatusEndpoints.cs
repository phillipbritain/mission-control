using System.Net;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.Monitor.Query.Logs;
using Azure.ResourceManager;
using Microsoft.Extensions.Options;
using MissionControl.Server.Packages;
using MissionControl.Server.Projects;

namespace MissionControl.Server.Status;

/// <summary>
/// A project's status page, one section per endpoint so a slow or failing source holds up only
/// its own section. A source that fails answers 502 with what went wrong, for the page to show.
/// </summary>
internal static class StatusEndpoints
{
    public static void AddStatusSources(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        builder.Services.AddSingleton(new AzureOptions(configuration["Azure:SubscriptionId"]));
        builder.Services.AddSingleton(new GitHubOptions(configuration["GitHub:Token"]));

        // The reader identity on Azure (AZURE_CLIENT_ID); the Azure CLI's sign-in on a local run.
        builder.Services.AddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
        builder.Services.AddSingleton(sp => new ArmClient(sp.GetRequiredService<TokenCredential>()));
        builder.Services.AddSingleton(sp => new LogsQueryClient(sp.GetRequiredService<TokenCredential>()));

        builder.Services.AddHttpClient<ISiteSource, AzureSiteSource>(client => client.Timeout = TimeSpan.FromSeconds(15));
        builder.Services.AddSingleton<ITelemetrySource, AppInsightsTelemetrySource>();
        builder.Services.AddHttpClient<IPackagesSource, GitHubPackagesSource>(client =>
        {
            client.BaseAddress = new Uri("https://api.github.com/");
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("mission-control");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        });
    }

    public static void MapStatus(this WebApplication app)
    {
        var project = app.MapGroup("/api/projects/{name}");

        project.MapGet("/site", (string name, IOptions<List<Project>> projects, ISiteSource site, CancellationToken cancellationToken) =>
            Read(projects, name, found => site.GetAsync(found, cancellationToken)));

        project.MapGet("/exceptions", (string name, IOptions<List<Project>> projects, ITelemetrySource telemetry, CancellationToken cancellationToken) =>
            Read(projects, name, found => telemetry.GetExceptionsAsync(found, cancellationToken)));

        project.MapGet("/logs", (string name, string? search, int? severity, string? range,
            IOptions<List<Project>> projects, ITelemetrySource telemetry, CancellationToken cancellationToken) =>
        {
            var logSearch = LogSearch.Parse(search, severity, range, out var problem);
            return logSearch is null
                ? Task.FromResult(Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest))
                : Read(projects, name, found => telemetry.SearchLogsAsync(found, logSearch, cancellationToken));
        });

        project.MapGet("/packages", (string name, IOptions<List<Project>> projects, IPackagesSource packages, CancellationToken cancellationToken) =>
            Read(projects, name, found => packages.GetAsync(found, cancellationToken)));
    }

    private static async Task<IResult> Read<T>(IOptions<List<Project>> projects, string name, Func<Project, Task<T>> read)
    {
        var found = projects.Value.FirstOrDefault(project => string.Equals(project.Name, name, StringComparison.OrdinalIgnoreCase));
        if (found is null)
            return Results.Problem($"No project is named {name}", statusCode: StatusCodes.Status404NotFound);

        try
        {
            return Results.Ok(await read(found));
        }
        catch (Exception error) when (error is SourceNotSetUpException or RequestFailedException or HttpRequestException
                                          or AuthenticationFailedException)
        {
            return Results.Problem(error.Message, statusCode: (int)HttpStatusCode.BadGateway);
        }
    }
}
