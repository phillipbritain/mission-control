namespace MissionControl.Server.Hosting;

internal static class BrowserApp
{
    /// <summary>
    /// The built page (wwwroot, filled by `dotnet publish`; in development Vite serves it instead).
    /// Any address that isn't a file or under /api gets index.html, so the page's own links work.
    /// </summary>
    public static void UseBrowserApp(this WebApplication app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapFallbackToFile("index.html");
    }
}
