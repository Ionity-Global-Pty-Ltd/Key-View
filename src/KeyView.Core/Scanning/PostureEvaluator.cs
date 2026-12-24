using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Computes a 0–100 security & hygiene posture score (A–F) from the scan: exposed machine-scope
/// secrets, unencrypted SSH keys, expiring/expired certificates, network-exposed localhost services
/// and .env files carrying credentials. Pure, deterministic, metadata-only — no values are read.
/// </summary>
public static class PostureEvaluator
{
    private static readonly HashSet<int> RiskyExposedPorts = new() { 22, 23, 135, 139, 445, 3389, 5900, 3306, 5432, 6379, 27017, 9200, 5984, 15672 };

    public static PostureReport Evaluate(ScanReport report, DateTimeOffset now)
    {
        int score = 100;
        var findings = new List<PostureFinding>();
        var fixes = new List<string>();

        void Add(string rule, string severity, int deduction, string title, string detail, string fix)
        {
            findings.Add(new PostureFinding(rule, severity, deduction, title, detail));
            score -= deduction;
            if (!fixes.Contains(fix)) fixes.Add(fix);
        }

        // 1) Machine-scope environment variables (visible to every user on the PC)
        var machineKeys = report.Keys.Where(k => k.Scope == KeyScope.Machine).ToList();
        if (machineKeys.Count > 0)
        {
            int ded = Math.Min(24, 12 * machineKeys.Count);
            Add("machine-scope-secrets", "high", ded, "Secrets stored in the Machine environment",
                $"{machineKeys.Count} key(s) live in HKLM\\...\\Session Manager\\Environment (visible to all users): {string.Join(", ", machineKeys.Select(k => k.Name))}.",
                "Move Machine-scope secrets to per-user variables or a secrets manager.");
        }

        // 2) Generic / unclassified high-entropy secrets
        var generic = report.Keys.Where(k => k.Category == KeyCategory.Environment).ToList();
        if (generic.Count > 0)
        {
            int ded = Math.Min(12, 4 * generic.Count);
            Add("unclassified-tokens", "medium", ded, "Unclassified tokens in the environment",
                $"{generic.Count} generic/high-entropy token(s) are set without a known provider type: {string.Join(", ", generic.Select(k => k.Name))}.",
                "Replace generic long-lived tokens with scoped provider keys or remove unused variables.");
        }

        // 3) Unencrypted SSH private keys
        var unencrypted = report.SshKeys.Where(s => s.HasPrivateKey && !s.Encrypted).ToList();
        if (unencrypted.Count > 0)
        {
            int ded = Math.Min(20, 10 * unencrypted.Count);
            Add("ssh-unencrypted", "high", ded, "SSH private keys without passphrase",
                $"{unencrypted.Count} unencrypted private key(s) in ~/.ssh: {string.Join(", ", unencrypted.Select(s => s.Name))}.",
                "Add a passphrase to SSH private keys (ssh-keygen -p -f <key>) or move them to an agent / hardware key.");
        }

        // 4) Expired / expiring certificates
        var expired = report.Certificates.Where(c => c.IsExpired).ToList();
        if (expired.Count > 0)
        {
            int ded = Math.Min(24, 12 * expired.Count);
            Add("cert-expired", "high", ded, "Expired certificates",
                $"{expired.Count} certificate(s) are expired: {string.Join(", ", expired.Select(c => c.Name))}.",
                "Remove or renew expired certificates in the certificate store / project folders.");
        }
        var expiring = report.Certificates.Where(c => !c.IsExpired && c.DaysRemaining is >= 0 and <= 30).ToList();
        if (expiring.Count > 0)
        {
            int ded = Math.Min(12, 6 * expiring.Count);
            Add("cert-expiring", "medium", ded, "Certificates expiring within 30 days",
                string.Join(", ", expiring.Select(c => $"{c.Name} ({c.DaysRemaining}d)")) + ".",
                "Renew certificates expiring within 30 days.");
        }

        // 5) Network-exposed localhost services
        var exposed = report.Services.Where(s => s.IsExposedToNetwork).ToList();
        if (exposed.Count > 0)
        {
            int ded = Math.Min(18, 6 * exposed.Count);
            var risky = exposed.Where(s => RiskyExposedPorts.Contains(s.Port)).ToList();
            if (risky.Count > 0) ded = Math.Min(26, ded + 8);
            Add("exposed-services", risky.Count > 0 ? "high" : "medium", ded, "Services listening on all interfaces",
                $"{exposed.Count} service(s) bound beyond loopback: {string.Join(", ", exposed.Select(s => $"{s.Service} :{s.Port}"))}." + (risky.Count > 0 ? $" Sensitive ports exposed: {string.Join(", ", risky.Select(s => s.Port))}." : ""),
                "Bind dev servers and databases to 127.0.0.1, or add firewall rules for services that must stay reachable.");
        }

        // 6) .env files holding credential-like variables
        var riskyEnv = report.EnvironmentFiles.Where(e => e.VariableNames.Any(n => KeyClassifier.IsSecretName(n) || KeyClassifier.TryGetAiProvider(n, out _))).ToList();
        if (riskyEnv.Count > 0)
        {
            int ded = Math.Min(12, 4 * riskyEnv.Count);
            Add("env-files", "medium", ded, ".env files contain credentials",
                $"{riskyEnv.Count} environment file(s) carry secret-like variables: {string.Join(", ", riskyEnv.Select(e => e.Name))}.",
                "Keep .env files out of version control (.gitignore), restrict file permissions and rotate keys they contain.");
        }

        // 7) AI footprint note (informational, no deduction — just encourages oversight)
        var providerKeys = report.Keys.Count(k => k.Category == KeyCategory.Ai);
        var aiTools = report.AiTools.Count(t => t.Present);
        if (providerKeys > 0 && aiTools > 0)
        {
            findings.Add(new PostureFinding("ai-governance", "info", 0, "Shadow AI footprint detected",
                $"{providerKeys} AI provider key(s) and {aiTools} AI tool(s)/runtime(s) are present on this machine."));
            const string aiFix = "Review the AI Footprint section and confirm every AI tool and key is sanctioned.";
            if (!fixes.Contains(aiFix)) fixes.Add(aiFix);
        }

        score = Math.Clamp(score, 0, 100);
        var (grade, headline) = score switch
        {
            >= 90 => ("A", "Strong posture — keep it clean"),
            >= 80 => ("B", "Good posture — a few small fixes"),
            >= 70 => ("C", "Fair posture — worth tidying up"),
            >= 60 => ("D", "Weak posture — several risks to fix"),
            >= 45 => ("E", "Poor posture — act on the fixes"),
            _ => ("F", "Critical posture — fix immediately"),
        };

        var ordered = findings.OrderByDescending(f => f.Deduction).ThenBy(f => f.Rule).ToList();
        return new PostureReport(score, grade, headline, ordered, fixes);
    }
}
