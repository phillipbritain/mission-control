// Local runs: the server and the page (Vite), started with `aspire start`.
var builder = DistributedApplication.CreateBuilder(args);

var server = builder.AddDotnetProject("server", "../MissionControl.Server/MissionControl.Server.csproj")
    .WithHttpHealthCheck("/health");

// Vite passes /api on to the server, so only the page's endpoint needs opening.
builder.AddViteApp("web", "../../../web")
    .WithEndpoint("http", endpoint => endpoint.Port = 5174)
    .WithReference(server)
    .WaitFor(server);

builder.Build().Run();
