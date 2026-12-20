using System.Text.Json;
using System.Text.RegularExpressions;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Detects installed command-line AI / cloud / developer connectors and whether they hold an active
/// local session. Runs fully offline: only checks executable presence on PATH and local config files.
/// It never invokes the CLIs, makes network calls, or exposes secret material.
/// </summary>
public sealed class CliScanner
{
    private readonly IScanEnvironment _env;
    private readonly string _home;
    private readonly string _appData;
    private readonly string _localAppData;

    public CliScanner(IScanEnvironment env)
    {
        _env = env;
        _home = env.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _appData = env.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _localAppData = env.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }

    public IReadOnlyList<CliConnector> Scan()
    {
        var probes = new Func<CliConnector?>[]
        {
            GitHubCli, Git, FirebaseCli, GoogleCloud, AzureCli, AwsCli, Docker, Npm,
            OpenCode, ClaudeCode, Ollama, Kubectl, Terraform, Vercel, Netlify, Wrangler, Supabase, Stripe,
        };

        var connectors = new List<CliConnector>();
        foreach (var probe in probes)
        {
            try
            {
                var result = probe();
                if (result is { Installed: true }) connectors.Add(result);
            }
            catch
            {
                // A single probe failing must never break the scan.
            }
        }

        return connectors
            .OrderByDescending(c => c.Active)
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // ---------------------------------------------------------------- Source control

    private CliConnector? GitHubCli()
    {
        var exe = _env.FindExecutable("gh");
        if (exe is null) return null;
        var cfg = FirstExisting(Path.Combine(_appData, "GitHub CLI", "hosts.yml"), Path.Combine(_appData, "gh", "hosts.yml")) ?? Path.Combine(_appData, "GitHub CLI", "hosts.yml");
        var text = _env.ReadAllText(cfg) ?? string.Empty;
        var active = text.Contains("oauth_token:", StringComparison.OrdinalIgnoreCase)
                     || text.Contains("user:", StringComparison.OrdinalIgnoreCase);
        var account = FirstMatch(text, @"(?m)^\s*user:\s*([^\s#]+)");
        return Connector("github-cli", "GitHub CLI", "Source Control", exe, active, cfg,
            active ? (account is null ? "Signed in" : $"Signed in as {account}") : "Installed — not signed in",
            account, active ? "gh stores its session token in hosts.yml for the signed-in accounts." : "No GitHub session found in hosts.yml.");
    }

    private CliConnector? Git()
    {
        var exe = _env.FindExecutable("git");
        if (exe is null) return null;
        var cfg = FirstExisting(Path.Combine(_home, ".gitconfig"), Path.Combine(_appData, "git", "config")) ?? Path.Combine(_home, ".gitconfig");
        var text = _env.ReadAllText(cfg) ?? string.Empty;
        var name = FirstMatch(text, @"(?ms)^\[user\].*?^\s*name\s*=\s*(.+?)\s*$");
        var email = FirstMatch(text, @"(?ms)^\[user\].*?^\s*email\s*=\s*(.+?)\s*$");
        var active = name is not null || email is not null;
        var status = active ? $"Configured — {name ?? email}" : "Installed — no git identity configured";
        return Connector("git", "Git", "Source Control", exe, active, cfg, status, name ?? email,
            active ? "User identity is set in ~/.gitconfig." : "~/.gitconfig has no [user] identity.");
    }

    // ---------------------------------------------------------------- Cloud & deploy

    private CliConnector? FirebaseCli()
    {
        var exe = _env.FindExecutable("firebase");
        if (exe is null) return null;
        var cfg = Path.Combine(_home, ".config", "configstore", "firebase-tools.json");
        var text = _env.ReadAllText(cfg);
        var active = false;
        string? account = null;
        if (!string.IsNullOrWhiteSpace(text))
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                if (root.TryGetProperty("tokens", out var tokens) && tokens.ValueKind == JsonValueKind.Object
                    && tokens.TryGetProperty("refresh_token", out var rt) && rt.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(rt.GetString()))
                    active = true;
                if (root.TryGetProperty("user", out var user) && user.ValueKind == JsonValueKind.Object
                    && user.TryGetProperty("email", out var email) && email.ValueKind == JsonValueKind.String)
                    account = email.GetString();
            }
            catch { /* malformed store → treat as not signed in */ }
        }
        return Connector("firebase", "Firebase CLI", "Cloud & Deploy", exe, active, cfg,
            active ? (account is null ? "Signed in" : $"Signed in as {account}") : "Installed — not signed in",
            account, active ? "Firebase CLI holds a refresh token for the signed-in Google account." : "No Firebase CLI session found.");
    }

    private CliConnector? GoogleCloud()
    {
        var exe = _env.FindExecutable("gcloud");
        if (exe is null) return null;
        var dir = Path.Combine(_appData, "gcloud");
        var creds = Path.Combine(dir, "credentials.db");
        var active = _env.FileExists(creds) && _env.FileLength(creds) > 0;
        string? account = null;
        if (active)
        {
            var activeConfig = (_env.ReadAllText(Path.Combine(dir, "active_config")) ?? "default").Trim();
            var cfgText = _env.ReadAllText(Path.Combine(dir, "configurations", "config_" + activeConfig));
            if (cfgText is not null) account = FirstMatch(cfgText, @"(?m)^\s*account\s*=\s*(.+?)\s*$");
        }
        return Connector("gcloud", "Google Cloud SDK", "Cloud & Deploy", exe, active, creds,
            active ? (account is null ? "Signed in" : $"Signed in as {account}") : "Installed — not signed in",
            account, active ? "gcloud stores OAuth credentials in credentials.db under AppData\\Roaming." : "No gcloud credential database found.");
    }

    private CliConnector? AzureCli()
    {
        var exe = _env.FindExecutable("az");
        if (exe is null) return null;
        var dir = Path.Combine(_home, ".azure");
        var profile = Path.Combine(dir, "azureProfile.json");
        var tokenCache = Path.Combine(dir, "msal_token_cache.json");
        var active = _env.FileExists(tokenCache) || _env.FileExists(profile);
        string? account = null;
        var text = _env.ReadAllText(profile);
        if (active && !string.IsNullOrWhiteSpace(text))
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.TryGetProperty("subscriptions", out var subs) && subs.ValueKind == JsonValueKind.Array)
                {
                    foreach (var sub in subs.EnumerateArray())
                    {
                        if (sub.TryGetProperty("user", out var user) && user.TryGetProperty("name", out var name)
                            && name.ValueKind == JsonValueKind.String)
                        {
                            account = name.GetString();
                            break;
                        }
                    }
                }
            }
            catch { /* ignore */ }
        }
        return Connector("azure-cli", "Azure CLI", "Cloud & Deploy", exe, active, active ? tokenCache : profile,
            active ? (account is null ? "Signed in" : $"Signed in as {account}") : "Installed — not signed in",
            account, active ? "Azure CLI keeps its MSAL token cache in ~/.azure." : "No Azure CLI session found.");
    }

    private CliConnector? AwsCli()
    {
        var exe = _env.FindExecutable("aws");
        if (exe is null) return null;
        var dir = Path.Combine(_home, ".aws");
        var creds = Path.Combine(dir, "credentials");
        var cfg = Path.Combine(dir, "config");
        var text = _env.ReadAllText(creds) ?? string.Empty;
        var env = _env.GetEnvironmentVariables(KeyScopeRef.Session);
        var envKey = env.TryGetValue("AWS_ACCESS_KEY_ID", out var v) && !string.IsNullOrWhiteSpace(v);
        var active = text.Contains("aws_access_key_id", StringComparison.OrdinalIgnoreCase) || envKey;
        var profile = FirstMatch(text, @"(?m)^\s*\[([^\]]+)\]\s*$");
        var status = active ? $"Configured — {(profile ?? "environment")} profile" : "Installed — no credentials configured";
        return Connector("aws-cli", "AWS CLI", "Cloud & Deploy", exe, active, active ? creds : cfg, status, profile,
            active ? "AWS credentials are configured locally." : "No AWS credentials file or environment key found.");
    }

    private CliConnector? Vercel()
    {
        var exe = _env.FindExecutable("vercel");
        if (exe is null) return null;
        var cfg = FirstExisting(Path.Combine(_appData, "com.vercel.cli", "Data", "auth.json"), Path.Combine(_home, ".vercel", "auth.json"), Path.Combine(_localAppData, "com.vercel.cli", "auth.json"));
        var active = cfg is not null;
        return Connector("vercel", "Vercel CLI", "Cloud & Deploy", exe, active, cfg ?? Path.Combine(_home, ".vercel"),
            active ? "Signed in" : "Installed — not signed in", null,
            active ? "Vercel CLI auth token file found." : "No Vercel CLI auth file found.");
    }

    private CliConnector? Netlify()
    {
        var exe = _env.FindExecutable("netlify");
        if (exe is null) return null;
        var cfg = FirstExisting(Path.Combine(_appData, "netlify", "Config", "config.json"), Path.Combine(_home, ".netlify", "config.json"), Path.Combine(_appData, "netlify", "config.json"));
        var active = cfg is not null;
        return Connector("netlify", "Netlify CLI", "Cloud & Deploy", exe, active, cfg ?? Path.Combine(_home, ".netlify"),
            active ? "Signed in" : "Installed — not signed in", null,
            active ? "Netlify CLI config found." : "No Netlify CLI config found.");
    }

    private CliConnector? Wrangler()
    {
        var exe = _env.FindExecutable("wrangler");
        if (exe is null) return null;
        var cfg = FirstExisting(
            Path.Combine(_appData, "xdg.config", ".wrangler", "config", "default.toml"),
            Path.Combine(_home, ".config", ".wrangler", "config", "default.toml"), Path.Combine(_appData, ".wrangler", "config", "default.toml"));
        var text = cfg is null ? null : _env.ReadAllText(cfg);
        var active = !string.IsNullOrWhiteSpace(text)
                     && (text.Contains("oauth_token", StringComparison.OrdinalIgnoreCase) || text.Contains("api_token", StringComparison.OrdinalIgnoreCase));
        var account = text is null ? null : FirstMatch(text, @"(?m)^\s*email\s*=\s*""([^""]+)""");
        return Connector("wrangler", "Wrangler (Cloudflare)", "Cloud & Deploy", exe, active, cfg ?? Path.Combine(_appData, "xdg.config", ".wrangler"),
            active ? (account is null ? "Signed in" : $"Signed in as {account}") : "Installed — not signed in", account,
            active ? "Wrangler OAuth/API token config found." : "Wrangler config has no active credentials.");
    }

    private CliConnector? Supabase()
    {
        var exe = _env.FindExecutable("supabase");
        if (exe is null) return null;
        var cfg = FirstExisting(Path.Combine(_home, ".supabase", "access-token"));
        var active = cfg is not null && _env.FileLength(cfg) > 0;
        return Connector("supabase", "Supabase CLI", "Cloud & Deploy", exe, active, cfg ?? Path.Combine(_home, ".supabase"),
            active ? "Signed in" : "Installed — not signed in", null,
            active ? "Supabase access token file found." : "No Supabase access token found.");
    }

    // ---------------------------------------------------------------- Runtime / packages

    private CliConnector? Docker()
    {
        var exe = _env.FindExecutable("docker");
        if (exe is null) return null;
        var cfg = Path.Combine(_home, ".docker", "config.json");
        var text = _env.ReadAllText(cfg) ?? string.Empty;
        var active = text.Contains("\"auths\"", StringComparison.OrdinalIgnoreCase)
                     || text.Contains("\"credsStore\"", StringComparison.OrdinalIgnoreCase)
                     || text.Contains("\"currentContext\"", StringComparison.OrdinalIgnoreCase);
        return Connector("docker", "Docker", "Containers", exe, active, cfg,
            active ? "Configured — registries/contexts present" : "Installed — default configuration", null,
            active ? "Docker client config found in ~/.docker/config.json." : "No Docker client configuration found.");
    }

    private CliConnector? Npm()
    {
        var exe = _env.FindExecutable("npm");
        if (exe is null) return null;
        var cfg = FirstExisting(Path.Combine(_home, ".npmrc"), Path.Combine(_appData, "npm", "etc", "npmrc"));
        var text = cfg is null ? null : _env.ReadAllText(cfg);
        var active = !string.IsNullOrWhiteSpace(text) && text.Contains("_authToken", StringComparison.OrdinalIgnoreCase);
        return Connector("npm", "npm", "Packages", exe, active, cfg ?? Path.Combine(_home, ".npmrc"),
            active ? "Registry token configured" : "Installed — no registry token", null,
            active ? "An npm registry auth token is present in .npmrc (value hidden)." : "No npm registry auth token found.");
    }

    // ---------------------------------------------------------------- AI & agents

    private CliConnector? OpenCode()
    {
        var exe = _env.FindExecutable("opencode");
        if (exe is null) return null;
        var dir = Path.Combine(_home, ".local", "share", "opencode");
        var auth = Path.Combine(dir, "auth.json");
        var db = Path.Combine(dir, "opencode.db");
        var active = (_env.FileExists(auth) && _env.FileLength(auth) > 0) || _env.FileExists(db);
        var cfg = _env.FileExists(auth) ? auth : (_env.FileExists(db) ? db : dir);
        return Connector("opencode", "OpenCode", "AI & Agents", exe, active, cfg,
            active ? "AI workspace configured" : "Installed — not configured", null,
            active ? "Local OpenCode session store found (contents not read)." : "No OpenCode session store found.");
    }

    private CliConnector? ClaudeCode()
    {
        var exe = _env.FindExecutable("claude");
        if (exe is null) return null;
        var creds = Path.Combine(_home, ".claude", ".credentials.json");
        var profile = Path.Combine(_home, ".claude.json");
        var credsText = _env.ReadAllText(creds) ?? string.Empty;
        var active = _env.FileExists(creds) && credsText.Length > 0
                     && (credsText.Contains("accessToken", StringComparison.OrdinalIgnoreCase)
                         || credsText.Contains("refreshToken", StringComparison.OrdinalIgnoreCase)
                         || credsText.Contains("claudeAiOauth", StringComparison.OrdinalIgnoreCase));
        string? account = null;
        if (active)
        {
            var text = _env.ReadAllText(profile);
            if (!string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    using var doc = JsonDocument.Parse(text);
                    if (doc.RootElement.TryGetProperty("oauthAccount", out var oauth)
                        && oauth.ValueKind == JsonValueKind.Object
                        && oauth.TryGetProperty("emailAddress", out var email)
                        && email.ValueKind == JsonValueKind.String)
                        account = email.GetString();
                }
                catch { /* ignore */ }
            }
        }
        return Connector("claude-code", "Claude Code", "AI & Agents", exe, active, creds,
            active ? (account is null ? "Signed in" : $"Signed in as {account}") : "Installed — not signed in",
            account, active ? "Claude Code credentials file found (contents not read)." : "No Claude Code credentials found.");
    }

    private CliConnector? Ollama()
    {
        var exe = _env.FindExecutable("ollama");
        if (exe is null) return null;
        var dir = Path.Combine(_home, ".ollama");
        var active = _env.DirectoryExists(dir);
        return Connector("ollama", "Ollama", "AI & Agents", exe, active, dir,
            active ? "Local runtime ready" : "Installed — no models folder yet", null,
            active ? "Local model store found in ~/.ollama." : "No local Ollama model store found.");
    }

    // ---------------------------------------------------------------- Infrastructure / payments

    private CliConnector? Kubectl()
    {
        var exe = _env.FindExecutable("kubectl");
        if (exe is null) return null;
        var cfg = Path.Combine(_home, ".kube", "config");
        var active = _env.FileExists(cfg) && _env.FileLength(cfg) > 0;
        var context = active ? FirstMatch(_env.ReadAllText(cfg) ?? string.Empty, @"(?m)^\s*current-context:\s*(.+?)\s*$") : null;
        return Connector("kubectl", "kubectl", "Infrastructure", exe, active, cfg,
            active ? (context is null ? "Cluster context configured" : $"Context — {context}") : "Installed — no kubeconfig",
            context, active ? "kubeconfig found in ~/.kube/config." : "No kubeconfig found.");
    }

    private CliConnector? Terraform()
    {
        var exe = _env.FindExecutable("terraform");
        if (exe is null) return null;
        var creds = FirstExisting(Path.Combine(_appData, "terraform.d", "credentials.tfrc.json"), Path.Combine(_home, ".terraform.d", "credentials.tfrc.json")) ?? Path.Combine(_appData, "terraform.d", "credentials.tfrc.json");
        var active = _env.FileExists(creds);
        return Connector("terraform", "Terraform", "Infrastructure", exe, active, active ? creds : Path.Combine(_appData, "terraform.d"),
            active ? "Registry credentials configured" : "Installed — no registry credentials", null,
            active ? "Terraform CLI credentials file found." : "No Terraform CLI credentials found.");
    }

    private CliConnector? Stripe()
    {
        var exe = _env.FindExecutable("stripe");
        if (exe is null) return null;
        var cfg = Path.Combine(_home, ".config", "stripe", "config.toml");
        var active = _env.FileExists(cfg) && _env.FileLength(cfg) > 0;
        return Connector("stripe", "Stripe CLI", "Payments", exe, active, cfg,
            active ? "Signed in" : "Installed — not signed in", null,
            active ? "Stripe CLI config found (contents not read)." : "No Stripe CLI config found.");
    }

    // ---------------------------------------------------------------- Helpers

    private static CliConnector Connector(
        string id, string name, string category, string exe, bool active, string? configPath,
        string status, string? account, string detail) =>
        new(id, name, category, Installed: true, Active: active, ExecutablePath: exe, Status: status,
            Account: account, ConfigPath: configPath, Detail: detail);

    private string? FirstExisting(params string[] paths)
    {
        foreach (var p in paths)
            if (!string.IsNullOrWhiteSpace(p) && _env.FileExists(p)) return p;
        return null;
    }

    private static string? FirstMatch(string text, string pattern)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var m = Regex.Match(text, pattern);
        if (!m.Success) return null;
        var value = m.Groups[1].Value.Trim();
        return value.Length == 0 ? null : value;
    }
}
