using System.ComponentModel.DataAnnotations;

namespace MissionControl.Server.Projects;

internal static class ProjectList
{
    /// <summary>
    /// Reads projects.json, copied beside the app by the build from the top of the repo, failing at startup if it is missing, lists no
    /// project, or names one twice.
    /// </summary>
    public static void AddProjects(this WebApplicationBuilder builder)
    {
        builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "projects.json"), optional: false, reloadOnChange: false);
        builder.Services.AddOptions<List<Project>>()
            .Configure(projects => projects.AddRange(builder.Configuration.GetSection("projects").GetChildren()
                .Select(section => section.Get<Project>() ?? throw new ValidationException($"Project {section.Path} is empty"))))
            .Validate(projects => projects.Count > 0, "projects.json lists no project")
            .Validate(projects => projects.DistinctBy(project => project.Name, StringComparer.OrdinalIgnoreCase).Count() == projects.Count,
                "projects.json names a project twice")
            .ValidateOnStart();
    }
}
