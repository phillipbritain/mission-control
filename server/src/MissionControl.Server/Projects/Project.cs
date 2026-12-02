namespace MissionControl.Server.Projects;

/// <summary>A project Mission Control shows, as projects.json lists it.</summary>
/// <param name="Name">Its name on screen.</param>
/// <param name="GitHubRepository">Its GitHub repository, as owner/name.</param>
/// <param name="SiteUrl">Its live site.</param>
/// <param name="ResourceGroup">The Azure resource group holding its resources.</param>
/// <param name="ContainerApp">Its Container App in that group.</param>
/// <param name="AppInsights">Its Application Insights resource in that group.</param>
public sealed record Project(
    string Name,
    string GitHubRepository,
    Uri SiteUrl,
    string ResourceGroup,
    string ContainerApp,
    string AppInsights);
