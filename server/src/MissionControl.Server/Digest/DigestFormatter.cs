using System.Globalization;
using System.Net;
using System.Text;

namespace MissionControl.Server.Digest;

/// <summary>Renders a <see cref="DigestReport"/> into plain text and HTML email bodies.</summary>
internal static class DigestFormatter
{
    public static FormattedDigest Format(DigestReport report)
    {
        var date = report.GeneratedAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var subject = $"Mission Control weekly digest — {date}";
        return new FormattedDigest(subject, FormatPlainText(report, date), FormatHtml(report, date));
    }

    private static string FormatPlainText(DigestReport report, string date)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Mission Control — Weekly Digest ({date})");
        if (report.MissionControlUrl is { } home)
            sb.AppendLine($"Dashboard: {home.ToString().TrimEnd('/')}");
        sb.AppendLine();

        foreach (var item in report.Projects)
        {
            sb.AppendLine($"=== {item.Project.Name} ===");
            if (ProjectUrl(report.MissionControlUrl, item.Project.Name) is { } projectUrl)
                sb.AppendLine($"Open in Mission Control: {projectUrl}");

            // Status & crashes
            if (item.Site.Succeeded)
            {
                var site = item.Site.Value!;
                var status = site.Up ? "Up" : "Down";
                var code = site.HttpStatus is { } s ? $" ({s})" : "";
                var rev = site.Revision is { } r ? $", revision {r.Name}" : "";
                sb.AppendLine($"Site: {status}{code}{rev}");
                if (!string.IsNullOrWhiteSpace(site.Problem))
                    sb.AppendLine($"  Problem: {site.Problem}");
            }
            else
            {
                sb.AppendLine($"Site: unavailable ({item.Site.Error})");
            }

            if (item.Exceptions.Succeeded)
            {
                var exceptions = item.Exceptions.Value!;
                var crashes = exceptions.Where(e => e.Crash).ToList();
                var totalCount = exceptions.Sum(e => e.Count);
                sb.AppendLine($"Crashes & exceptions (7d): {crashes.Count} crash {(crashes.Count == 1 ? "kind" : "kinds")}, {exceptions.Count} total exception {(exceptions.Count == 1 ? "kind" : "kinds")} ({totalCount} {(totalCount == 1 ? "event" : "events")})");
                foreach (var ex in exceptions.Take(5))
                {
                    var tag = ex.Crash ? "[CRASH] " : "";
                    sb.AppendLine($"  - {tag}{ex.ExceptionType} x{ex.Count}: {ex.Message}");
                }
            }
            else
            {
                sb.AppendLine($"Crashes & exceptions (7d): unavailable ({item.Exceptions.Error})");
            }

            // Resource usage & telemetry cap
            if (item.Usage.Succeeded)
            {
                var usage = item.Usage.Value!;
                sb.AppendLine($"Resource usage (last {usage.RangeDays}d):");
                if (usage.Cpu is { } cpu)
                    sb.AppendLine($"  CPU: {cpu.Average.ToString("F3", CultureInfo.InvariantCulture)} cores avg, {cpu.Max.ToString("F3", CultureInfo.InvariantCulture)} peak" +
                                  (cpu.Limit is { } l ? $" (limit {l.ToString("G", CultureInfo.InvariantCulture)} cores)" : ""));
                if (usage.Memory is { } mem)
                    sb.AppendLine($"  Memory: {Math.Round(mem.Average).ToString("F0", CultureInfo.InvariantCulture)} MiB avg, {Math.Round(mem.Max).ToString("F0", CultureInfo.InvariantCulture)} MiB peak" +
                                  (mem.Limit is { } ml ? $" (limit {Math.Round(ml).ToString("F0", CultureInfo.InvariantCulture)} MiB)" : ""));
                if (usage.Replicas is { } rep)
                    sb.AppendLine($"  Replicas: {rep.Average.ToString("F1", CultureInfo.InvariantCulture)} avg, {Math.Round(rep.Max).ToString("F0", CultureInfo.InvariantCulture)} peak");
                if (usage.Telemetry is { } tel)
                {
                    var pctFree = (tel.MonthToDateGb / tel.FreeAllowanceGb) * 100.0;
                    sb.AppendLine($"  Telemetry MTD: {FormatGb(tel.MonthToDateGb)} / {tel.FreeAllowanceGb.ToString("F0", CultureInfo.InvariantCulture)} GB free ({pctFree.ToString("F1", CultureInfo.InvariantCulture)}%)");
                    if (tel.DailyCapGb is { } cap)
                    {
                        sb.AppendLine($"  Daily telemetry cap ({cap.ToString("F2", CultureInfo.InvariantCulture)} GB/day):");
                        foreach (var day in tel.Days)
                        {
                            var pct = day.PercentOfCap is { } p ? $" ({p.ToString("F1", CultureInfo.InvariantCulture)}% of cap)" : "";
                            sb.AppendLine($"    {day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}: {FormatGb(day.Gb)}{pct}");
                        }
                    }
                    else
                    {
                        sb.AppendLine("  Daily telemetry cap: uncapped");
                    }
                }
                foreach (var problem in usage.Problems)
                    sb.AppendLine($"  Note: {problem}");
            }
            else
            {
                sb.AppendLine($"Resource usage: unavailable ({item.Usage.Error})");
            }

            // Costs
            if (item.Costs.Succeeded)
            {
                var c = item.Costs.Value!;
                sb.AppendLine($"Costs: {FormatMoney(c.MonthToDate, c.Currency)} MTD, estimated {FormatMoney(c.EstimatedMonth, c.Currency)} for the month ({c.EstimateSource})");
            }
            else
            {
                sb.AppendLine($"Costs: unavailable ({item.Costs.Error})");
            }

            // Page views
            if (item.PageViews.Succeeded)
            {
                var pv = item.PageViews.Value!;
                sb.AppendLine($"Page views (7d): {pv.Views} views, {pv.UniqueViewers} unique viewers");
            }
            else
            {
                sb.AppendLine($"Page views (7d): unavailable ({item.PageViews.Error})");
            }

            // Packages
            if (item.Packages.Succeeded)
            {
                var pkg = item.Packages.Value!;
                sb.AppendLine($"Packages: {pkg.SecurityAlerts.Count} open security {(pkg.SecurityAlerts.Count == 1 ? "alert" : "alerts")}, {pkg.PullRequests.Count} outdated package {(pkg.PullRequests.Count == 1 ? "PR" : "PRs")}");
                foreach (var alert in pkg.SecurityAlerts.Take(5))
                    sb.AppendLine($"  - [{alert.Severity}] {alert.Package} ({alert.Ecosystem}): {alert.Summary}");
                foreach (var pr in pkg.PullRequests.Take(5))
                    sb.AppendLine($"  - PR #{pr.Number}: {pr.Title}");
            }
            else
            {
                sb.AppendLine($"Packages: unavailable ({item.Packages.Error})");
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static string FormatHtml(DigestReport report, string date)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!doctype html><html><body style=\"font-family:system-ui,sans-serif;line-height:1.5;color:#111;max-width:640px;margin:0 auto;padding:16px;\">");
        sb.AppendLine($"<h1 style=\"margin-top:0;\">Mission Control — Weekly Digest ({Enc(date)})</h1>");
        if (report.MissionControlUrl is { } home)
        {
            var homeHref = home.ToString().TrimEnd('/');
            sb.AppendLine($"<p><a href=\"{Enc(homeHref)}\">Open Mission Control</a></p>");
        }

        foreach (var item in report.Projects)
        {
            var projectUrl = ProjectUrl(report.MissionControlUrl, item.Project.Name);
            var heading = projectUrl is null
                ? Enc(item.Project.Name)
                : $"<a href=\"{Enc(projectUrl)}\">{Enc(item.Project.Name)}</a>";
            sb.AppendLine($"<hr style=\"border:none;border-top:1px solid #ddd;margin:20px 0;\">");
            sb.AppendLine($"<h2>{heading}</h2>");

            sb.AppendLine("<ul>");
            // Site
            if (item.Site.Succeeded)
            {
                var site = item.Site.Value!;
                var status = site.Up ? "Up" : "Down";
                var code = site.HttpStatus is { } s ? $" ({s})" : "";
                var rev = site.Revision is { } r ? $", revision {Enc(r.Name)}" : "";
                var problem = !string.IsNullOrWhiteSpace(site.Problem) ? $" — {Enc(site.Problem)}" : "";
                sb.AppendLine($"<li><strong>Site:</strong> {status}{code}{rev}{problem}</li>");
            }
            else
            {
                sb.AppendLine($"<li><strong>Site:</strong> unavailable ({Enc(item.Site.Error!)})</li>");
            }

            // Crashes & exceptions
            if (item.Exceptions.Succeeded)
            {
                var exceptions = item.Exceptions.Value!;
                var crashes = exceptions.Count(e => e.Crash);
                var total = exceptions.Sum(e => e.Count);
                sb.AppendLine($"<li><strong>Crashes &amp; exceptions (7d):</strong> {crashes} crash {(crashes == 1 ? "kind" : "kinds")}, {exceptions.Count} total exception {(exceptions.Count == 1 ? "kind" : "kinds")} ({total} {(total == 1 ? "event" : "events")})");
                if (exceptions.Count > 0)
                {
                    sb.AppendLine("<ul>");
                    foreach (var ex in exceptions.Take(5))
                    {
                        var tag = ex.Crash ? "<strong>[CRASH]</strong> " : "";
                        sb.AppendLine($"<li>{tag}{Enc(ex.ExceptionType)} &times;{ex.Count}: {Enc(ex.Message)}</li>");
                    }
                    sb.AppendLine("</ul>");
                }
                sb.AppendLine("</li>");
            }
            else
            {
                sb.AppendLine($"<li><strong>Crashes &amp; exceptions (7d):</strong> unavailable ({Enc(item.Exceptions.Error!)})</li>");
            }

            // Resource usage
            if (item.Usage.Succeeded)
            {
                var usage = item.Usage.Value!;
                var parts = new List<string>();
                if (usage.Cpu is { } cpu)
                    parts.Add($"CPU {cpu.Average.ToString("F3", CultureInfo.InvariantCulture)} avg / {cpu.Max.ToString("F3", CultureInfo.InvariantCulture)} peak cores");
                if (usage.Memory is { } mem)
                    parts.Add($"Memory {Math.Round(mem.Average).ToString("F0", CultureInfo.InvariantCulture)} avg / {Math.Round(mem.Max).ToString("F0", CultureInfo.InvariantCulture)} peak MiB");
                if (usage.Replicas is { } rep)
                    parts.Add($"Replicas {rep.Average.ToString("F1", CultureInfo.InvariantCulture)} avg / {Math.Round(rep.Max).ToString("F0", CultureInfo.InvariantCulture)} peak");
                sb.AppendLine($"<li><strong>Resource usage (7d):</strong> {Enc(parts.Count > 0 ? string.Join(" · ", parts) : "No data")}</li>");

                if (usage.Telemetry is { } tel)
                {
                    var pctFree = (tel.MonthToDateGb / tel.FreeAllowanceGb) * 100.0;
                    var capPart = tel.DailyCapGb is { } cap
                        ? $" · peak day {FormatGb(tel.PeakDayGb)} ({(tel.PeakPercentOfCap ?? 0).ToString("F1", CultureInfo.InvariantCulture)}% of {cap.ToString("F2", CultureInfo.InvariantCulture)} GB cap)"
                        : " · daily cap: uncapped";
                    sb.AppendLine($"<li><strong>Telemetry:</strong> {Enc(FormatGb(tel.MonthToDateGb))} / {tel.FreeAllowanceGb.ToString("F0", CultureInfo.InvariantCulture)} GB free ({pctFree.ToString("F1", CultureInfo.InvariantCulture)}%){Enc(capPart)}</li>");
                }
            }
            else
            {
                sb.AppendLine($"<li><strong>Resource usage:</strong> unavailable ({Enc(item.Usage.Error!)})</li>");
            }

            // Costs
            if (item.Costs.Succeeded)
            {
                var c = item.Costs.Value!;
                sb.AppendLine($"<li><strong>Costs:</strong> {Enc(FormatMoney(c.MonthToDate, c.Currency))} MTD · estimated {Enc(FormatMoney(c.EstimatedMonth, c.Currency))} ({Enc(c.EstimateSource)})</li>");
            }
            else
            {
                sb.AppendLine($"<li><strong>Costs:</strong> unavailable ({Enc(item.Costs.Error!)})</li>");
            }

            // Page views
            if (item.PageViews.Succeeded)
            {
                var pv = item.PageViews.Value!;
                sb.AppendLine($"<li><strong>Page views (7d):</strong> {pv.Views} views, {pv.UniqueViewers} unique viewers</li>");
            }
            else
            {
                sb.AppendLine($"<li><strong>Page views (7d):</strong> unavailable ({Enc(item.PageViews.Error!)})</li>");
            }

            // Packages
            if (item.Packages.Succeeded)
            {
                var pkg = item.Packages.Value!;
                sb.AppendLine($"<li><strong>Packages:</strong> {pkg.SecurityAlerts.Count} open security {(pkg.SecurityAlerts.Count == 1 ? "alert" : "alerts")}, {pkg.PullRequests.Count} outdated package {(pkg.PullRequests.Count == 1 ? "PR" : "PRs")}");
                if (pkg.SecurityAlerts.Count > 0 || pkg.PullRequests.Count > 0)
                {
                    sb.AppendLine("<ul>");
                    foreach (var alert in pkg.SecurityAlerts.Take(5))
                        sb.AppendLine($"<li>[{Enc(alert.Severity)}] <a href=\"{Enc(alert.Url.ToString())}\">{Enc(alert.Package)} ({Enc(alert.Ecosystem)})</a>: {Enc(alert.Summary)}</li>");
                    foreach (var pr in pkg.PullRequests.Take(5))
                        sb.AppendLine($"<li><a href=\"{Enc(pr.Url.ToString())}\">PR #{pr.Number}: {Enc(pr.Title)}</a></li>");
                    sb.AppendLine("</ul>");
                }
                sb.AppendLine("</li>");
            }
            else
            {
                sb.AppendLine($"<li><strong>Packages:</strong> unavailable ({Enc(item.Packages.Error!)})</li>");
            }

            sb.AppendLine("</ul>");

            if (item.Usage.Succeeded && item.Usage.Value!.Telemetry is { DailyCapGb: not null, Days.Count: > 0 } telemetry)
            {
                sb.AppendLine("<table style=\"border-collapse:collapse;font-size:13px;margin:8px 0;\">");
                sb.AppendLine("<thead><tr><th style=\"text-align:left;padding:4px 12px 4px 0;border-bottom:1px solid #ddd;\">Day (UTC)</th><th style=\"text-align:left;padding:4px 12px 4px 0;border-bottom:1px solid #ddd;\">Telemetry</th><th style=\"text-align:left;padding:4px 0;border-bottom:1px solid #ddd;\">Of cap</th></tr></thead><tbody>");
                foreach (var day in telemetry.Days)
                {
                    var pct = day.PercentOfCap is { } p ? $"{p.ToString("F1", CultureInfo.InvariantCulture)}%" : "—";
                    sb.AppendLine($"<tr><td style=\"padding:3px 12px 3px 0;\">{Enc(day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))}</td><td style=\"padding:3px 12px 3px 0;\">{Enc(FormatGb(day.Gb))}</td><td style=\"padding:3px 0;\">{Enc(pct)}</td></tr>");
                }
                sb.AppendLine("</tbody></table>");
            }
        }

        sb.AppendLine("</body></html>");
        return sb.ToString();
    }

    private static string? ProjectUrl(Uri? baseUrl, string projectName) =>
        baseUrl is null ? null : $"{baseUrl.ToString().TrimEnd('/')}/projects/{Uri.EscapeDataString(projectName)}";

    private static string FormatMoney(decimal amount, string currency) =>
        string.Equals(currency, "USD", StringComparison.OrdinalIgnoreCase)
            ? $"${amount.ToString("F2", CultureInfo.InvariantCulture)}"
            : $"{amount.ToString("F2", CultureInfo.InvariantCulture)} {currency}";

    private static string FormatGb(double gb) =>
        gb == 0 ? "0 MB"
        : gb < 0.01 ? $"{(gb * 1000).ToString("F2", CultureInfo.InvariantCulture)} MB"
        : $"{gb.ToString("F2", CultureInfo.InvariantCulture)} GB";

    private static string Enc(string value) => WebUtility.HtmlEncode(value);
}
