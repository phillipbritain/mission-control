using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using MissionControl.Server.Projects;

namespace MissionControl.Server.Tests;

public sealed class ProjectsTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Lists_the_projects_in_projects_json()
    {
        var projects = await factory.CreateClient().GetFromJsonAsync<List<Project>>("/api/projects", TestContext.Current.CancellationToken);

        var scoreMap = Assert.Single(projects!, project => project.Name == "ScoreMap");
        Assert.Equal("phillipbritain/ScoreMap", scoreMap.GitHubRepository);
        Assert.Equal("scoremap-rg", scoreMap.ResourceGroup);
        Assert.Equal("scoremap-insights", scoreMap.AppInsights);
    }

    [Fact]
    public async Task Reports_healthy()
    {
        var response = await factory.CreateClient().GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void Will_not_start_when_a_project_is_named_twice()
    {
        using var twice = factory.WithWebHostBuilder(host => host.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["projects:1:name"] = "scoremap",
                ["projects:1:gitHubRepository"] = "phillipbritain/ScoreMap",
                ["projects:1:siteUrl"] = "https://example.com",
                ["projects:1:resourceGroup"] = "scoremap-rg",
                ["projects:1:containerApp"] = "scoremap",
                ["projects:1:appInsights"] = "scoremap-insights",
            })));

        var error = Assert.ThrowsAny<Exception>(() => twice.CreateClient());

        Assert.Contains("names a project twice", error.ToString());
    }
}
