using Azure;
using Azure.Identity;
using Azure.ResourceManager;
using Azure.ResourceManager.AppContainers;
using MissionControl.Server.Projects;

namespace MissionControl.Server.Status;

/// <summary>Asks the site itself whether it is up, and Azure Resource Manager for its revision.</summary>
internal sealed class AzureSiteSource(HttpClient http, ArmClient arm, AzureOptions azure) : ISiteSource
{
    public async Task<SiteStatus> GetAsync(Project project, CancellationToken cancellationToken)
    {
        var probe = ProbeAsync(project.SiteUrl, cancellationToken);
        var revision = ReadRevisionAsync(project, cancellationToken);
        var (up, status, siteProblem) = await probe;
        var (current, revisionProblem) = await revision;
        var problem = string.Join(". ", new[] { siteProblem, revisionProblem }.OfType<string>());
        return new SiteStatus(up, status, problem.Length > 0 ? problem : null, current);
    }

    private async Task<(bool Up, int? Status, string? Problem)> ProbeAsync(Uri site, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync(site, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return response.IsSuccessStatusCode
                ? (true, (int)response.StatusCode, null)
                : (false, (int)response.StatusCode, $"The site answered {(int)response.StatusCode} {response.ReasonPhrase}");
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return (false, null, $"The site didn't answer: {error.Message}");
        }
    }

    private async Task<(Revision? Revision, string? Problem)> ReadRevisionAsync(Project project, CancellationToken cancellationToken)
    {
        try
        {
            var id = ContainerAppResource.CreateResourceIdentifier(azure.RequireSubscriptionId(), project.ResourceGroup, project.ContainerApp);
            var app = (await arm.GetContainerAppResource(id).GetAsync(cancellationToken)).Value;
            var name = app.Data.LatestReadyRevisionName;
            if (string.IsNullOrEmpty(name))
                return (null, "The Container App has no ready revision");

            var revision = (await app.GetContainerAppRevisionAsync(name, cancellationToken)).Value.Data;
            return (new Revision(name, revision.Template?.Containers.FirstOrDefault()?.Image,
                revision.RunningState?.ToString(), revision.HealthState?.ToString(), revision.CreatedOn), null);
        }
        catch (RequestFailedException error)
        {
            return (null, $"Azure couldn't read the revision: {error.Status} {error.ErrorCode}");
        }
        // Whether the site is up doesn't need Azure, so it is still shown without it.
        catch (Exception error) when (error is SourceNotSetUpException or AuthenticationFailedException)
        {
            return (null, error.Message);
        }
    }
}
