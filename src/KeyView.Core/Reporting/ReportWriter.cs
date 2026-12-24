using System.Text;
using KeyView.Core.Models;

namespace KeyView.Core.Reporting;

/// <summary>Builds a sanitised Markdown posture / audit report from a scan (metadata only — never secret values).</summary>
public static class ReportWriter
{
    public static string BuildMarkdown(ScanReport r)
    {
        var sb = new StringBuilder();
        string now = r.ScannedAt.ToString("yyyy-MM-dd HH:mm:ss");
        sb.AppendLine("# Key-View by Ionity Global — Security & AI Footprint Report");
        sb.AppendLine();
        sb.AppendLine($"**Generated:** {now}  ");
        if (r.Posture is { } p) sb.AppendLine($"**Posture:** {p.Score}/100 · Grade **{p.Grade}** — {p.Headline}  ");
        sb.AppendLine($"**Network:** {(r.NetworkAvailable ? "online" : "offline")}  ");
        sb.AppendLine("**Privacy:** metadata only — secret values are never included in this report.");
        sb.AppendLine();

        sb.AppendLine("## Summary");
        sb.AppendLine();
        sb.AppendLine("| Area | Count |");
        sb.AppendLine("|---|---|");
        sb.AppendLine($"| Active environment keys (AI: {r.AiKeyCount}) | {r.ActiveKeyCount} |");
        sb.AppendLine($"| SSH keys | {r.SshKeyCount} |");
        sb.AppendLine($"| Certificates | {r.CertificateCount} |");
        sb.AppendLine($"| Environment files | {r.EnvironmentFileCount} |");
        sb.AppendLine($"| Localhost services | {r.LocalServiceCount} |");
        sb.AppendLine($"| AI footprint items (Shadow AI) | {r.AiToolCount} |");
        sb.AppendLine($"| CLI connectors active / installed | {r.ActiveConnectorCount} / {r.InstalledConnectorCount} |");
        sb.AppendLine();

        if (r.Posture is { } posture)
        {
            sb.AppendLine($"## Posture — {posture.Score}/100 (Grade {posture.Grade})");
            sb.AppendLine();
            sb.AppendLine(posture.Headline);
            sb.AppendLine();
            if (posture.Findings.Count > 0)
            {
                sb.AppendLine("| Severity | Deduction | Finding | Detail |");
                sb.AppendLine("|---|---|---|---|");
                foreach (var f in posture.Findings)
                    sb.AppendLine($"| {f.Severity} | {(f.Deduction > 0 ? "-" + f.Deduction : "0")} | {f.Title} | {Clean(f.Detail)} |");
                sb.AppendLine();
            }
            if (posture.Recommendations.Count > 0)
            {
                sb.AppendLine("### Recommended fixes");
                sb.AppendLine();
                foreach (var fix in posture.Recommendations) sb.AppendLine($"- {fix}");
                sb.AppendLine();
            }
        }

        sb.AppendLine("## AI Footprint (Shadow AI discovery)");
        sb.AppendLine();
        if (r.AiTools.Count == 0) sb.AppendLine("No AI tools, runtimes, provider keys or AI services detected.");
        else
        {
            sb.AppendLine("| Category | Name | Running | Detail |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var t in r.AiTools) sb.AppendLine($"| {t.Category} | {Clean(t.Name)} | {(t.Running ? "yes" : "no")} | {Clean(t.Detail)} |");
        }
        sb.AppendLine();

        sb.AppendLine("## Environment keys (metadata only)");
        sb.AppendLine();
        if (r.Keys.Count == 0) sb.AppendLine("No active environment keys found.");
        else
        {
            sb.AppendLine("| Name | Category | Scope | Detected as | Length | Fingerprint | Source |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var k in r.Keys)
                sb.AppendLine($"| `{k.Name}` | {k.Category} | {k.Scope} | {Clean(k.Provider ?? "—")} | {k.ValueLength} | `{k.Fingerprint}` | `{k.Source}` |");
        }
        sb.AppendLine();

        sb.AppendLine("## SSH keys");
        sb.AppendLine();
        if (r.SshKeys.Count == 0) sb.AppendLine("No SSH keys found in ~/.ssh.");
        else
        {
            sb.AppendLine("| Name | Algorithm | State | Fingerprint | Comment | Path |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (var s in r.SshKeys)
            {
                string st = s.HasPrivateKey ? (s.Encrypted ? "private · encrypted" : "private · unencrypted") : "public only";
                sb.AppendLine($"| `{s.Name}` | {s.Algorithm} | {st} | `{(string.IsNullOrEmpty(s.Fingerprint) ? "—" : s.Fingerprint)}` | {Clean(s.Comment ?? "—")} | `{s.Path}` |");
            }
        }
        sb.AppendLine();

        sb.AppendLine("## Certificates");
        sb.AppendLine();
        if (r.Certificates.Count == 0) sb.AppendLine("No certificates found.");
        else
        {
            sb.AppendLine("| Name | Format | Issuer | Valid until | Days left | Thumbprint | Source |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var c in r.Certificates)
                sb.AppendLine($"| {Clean(c.Name)} | {c.Format} | {Clean(c.Issuer)} | {(c.NotAfter is null ? "—" : c.NotAfter.Value.ToString("yyyy-MM-dd"))} | {(c.IsExpired ? "EXPIRED" : c.DaysRemaining?.ToString() ?? "—")} | `{(string.IsNullOrEmpty(c.Thumbprint) ? "—" : c.Thumbprint)}` | {c.Source} |");
        }
        sb.AppendLine();

        sb.AppendLine("## Environment files (.env — names only)");
        sb.AppendLine();
        if (r.EnvironmentFiles.Count == 0) sb.AppendLine("No .env files found.");
        else
        {
            sb.AppendLine("| File | Path | Variables | Names |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var e in r.EnvironmentFiles)
                sb.AppendLine($"| `{e.Name}` | `{e.Path}` | {e.VariableCount} | {Clean(string.Join(", ", e.VariableNames))} |");
        }
        sb.AppendLine();

        sb.AppendLine("## Localhost services");
        sb.AppendLine();
        if (r.Services.Count == 0) sb.AppendLine("No listening TCP services found.");
        else
        {
            sb.AppendLine("| Port | Bind | Addresses | Service | Endpoint |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var s in r.Services)
                sb.AppendLine($"| {s.Port} | {(s.IsLoopbackOnly ? "localhost" : "ALL INTERFACES")} | `{s.Addresses}` | {Clean(s.Service)} | `{s.Url}` |");
        }
        sb.AppendLine();

        sb.AppendLine("## CLI connectors");
        sb.AppendLine();
        if (r.Connectors.Count == 0) sb.AppendLine("No CLI connectors detected.");
        else
        {
            sb.AppendLine("| Connector | Active | Status | Evidence |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var c in r.Connectors)
                sb.AppendLine($"| {Clean(c.Name)} | {(c.Active ? "yes" : "no")} | {Clean(c.Status)} | `{c.ConfigPath ?? "—"}` |");
        }
        sb.AppendLine();

        sb.AppendLine("## Recent activity log");
        sb.AppendLine();
        if (r.ActivityLog.Count == 0) sb.AppendLine("No activity events yet.");
        else
        {
            sb.AppendLine("| Time | Kind | Action | Name | Status | Uptime | Description |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var ev in r.ActivityLog)
                sb.AppendLine($"| {ev.Timestamp:HH:mm:ss} | {ev.Kind} | {ev.Action} | {Clean(ev.Name)} | {Clean(ev.Status)} | {(ev.Active ? FormatUptime(ev.UptimeSeconds) : "—")} | {Clean(ev.Description)} |");
        }
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine("*Key-View by Ionity Global · MIT License · https://key-view.ionity.co.za · values are never shown, stored or transmitted.*");
        return sb.ToString();
    }

    private static string Clean(string text) => (text ?? string.Empty).Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ").Trim();

    private static string FormatUptime(long seconds)
    {
        if (seconds < 60) return "now";
        if (seconds < 3600) return $"{seconds / 60}m";
        if (seconds < 86400) return $"{seconds / 3600}h {(seconds % 3600) / 60}m";
        return $"{seconds / 86400}d {(seconds % 86400) / 3600}h";
    }
}
