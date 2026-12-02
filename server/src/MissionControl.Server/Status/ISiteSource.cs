using MissionControl.Server.Projects;

namespace MissionControl.Server.Status;

/// <summary>Reads whether a project's site is up, and its Container App's current revision.</summary>
public interface ISiteSource
{
    Task<SiteStatus> GetAsync(Project project, CancellationToken cancellationToken);
}
