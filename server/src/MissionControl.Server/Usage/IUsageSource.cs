using MissionControl.Server.Projects;

namespace MissionControl.Server.Usage;

public interface IUsageSource
{
    Task<ProjectUsage> GetAsync(Project project, CancellationToken cancellationToken);
}
