using MissionControl.Server.Projects;

namespace MissionControl.Server.Costs;

public interface ICostsSource
{
    Task<ProjectCosts> GetAsync(Project project, CancellationToken cancellationToken);
}
