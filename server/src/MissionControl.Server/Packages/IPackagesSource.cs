using MissionControl.Server.Projects;

namespace MissionControl.Server.Packages;

/// <summary>Reads a project's outdated packages and security alerts.</summary>
public interface IPackagesSource
{
    Task<ProjectPackages> GetAsync(Project project, CancellationToken cancellationToken);
}
