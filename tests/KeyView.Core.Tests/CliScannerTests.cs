using KeyView.Core.Scanning;

namespace KeyView.Core.Tests;

public class CliScannerTests
{
    private const string Home = @"C:\Users\tester";
    private const string AppData = @"C:\Users\tester\AppData\Roaming";
    private const string LocalAppData = @"C:\Users\tester\AppData\Local";

    private static FakeScanEnvironment BuildEnv()
    {
        var env = new FakeScanEnvironment();
        env.Folders[Environment.SpecialFolder.UserProfile.ToString()] = Home;
        env.Folders[Environment.SpecialFolder.ApplicationData.ToString()] = AppData;
        env.Folders[Environment.SpecialFolder.LocalApplicationData.ToString()] = LocalAppData;

        // GitHub CLI — signed in
        env.Executables["gh"] = @"C:\Program Files\GitHub CLI\gh.exe";
        env.Files[Path.Combine(AppData, "GitHub CLI", "hosts.yml")] =
            "github.com:\n    user: octocat\n    oauth_token: gho_SUPERSECRET\n";

        // Firebase CLI — signed in
        env.Executables["firebase"] = Path.Combine(AppData, "npm", "firebase.cmd");
        env.Files[Path.Combine(Home, ".config", "configstore", "firebase-tools.json")] =
            "{\"tokens\":{\"refresh_token\":\"1//REFRESHSECRET\"},\"user\":{\"email\":\"ai@example.com\"}}";

        // gcloud — signed in via credentials.db + config_default
        env.Executables["gcloud"] = @"C:\Google\Cloud SDK\bin\gcloud.cmd";
        env.Files[Path.Combine(AppData, "gcloud", "credentials.db")] = "SQLite format 3 fake credentials";
        env.Files[Path.Combine(AppData, "gcloud", "active_config")] = "default";
        env.Files[Path.Combine(AppData, "gcloud", "configurations", "config_default")] = "account = cloud@example.com\n";

        // npm — installed, no token
        env.Executables["npm"] = @"C:\Program Files\nodejs\npm.cmd";

        // Claude Code — signed in
        env.Executables["claude"] = Path.Combine(Home, ".local", "bin", "claude.exe");
        env.Files[Path.Combine(Home, ".claude", ".credentials.json")] = "{\"claudeAiOauth\":{\"accessToken\":\"sk-ant-SECRET\"}}";
        env.Files[Path.Combine(Home, ".claude.json")] = "{\"oauthAccount\":{\"emailAddress\":\"claude@example.com\"}}";

        // Docker config present
        env.Executables["docker"] = @"C:\Program Files\Docker\docker.exe";
        env.Files[Path.Combine(Home, ".docker", "config.json")] = "{\"auths\":{\"registry.example.com\":{}},\"credsStore\":\"desktop\"}";

        // Ollama models folder
        env.Executables["ollama"] = Path.Combine(LocalAppData, "Programs", "Ollama", "ollama.exe");
        env.Dirs.Add(Path.Combine(Home, ".ollama"));

        // NOT installed: aws, kubectl, vercel, stripe ...
        return env;
    }

    [Fact]
    public void Detects_installed_connectors_and_active_state()
    {
        var connectors = new CliScanner(BuildEnv()).Scan();
        var byId = connectors.ToDictionary(c => c.Id);

        Assert.True(byId["github-cli"].Installed);
        Assert.True(byId["github-cli"].Active);
        Assert.Equal("Signed in as octocat", byId["github-cli"].Status);
        Assert.Equal("octocat", byId["github-cli"].Account);

        var firebase = byId["firebase"];
        Assert.True(firebase.Active);
        Assert.Equal("Signed in as ai@example.com", firebase.Status);
        Assert.EndsWith("firebase-tools.json", firebase.ConfigPath);

        var gcloud = byId["gcloud"];
        Assert.True(gcloud.Active);
        Assert.Equal("Signed in as cloud@example.com", gcloud.Status);

        var npm = byId["npm"];
        Assert.True(npm.Installed);
        Assert.False(npm.Active);
        Assert.Equal("Installed — no registry token", npm.Status);

        var claude = byId["claude-code"];
        Assert.True(claude.Active);
        Assert.Equal("Signed in as claude@example.com", claude.Status);

        Assert.True(byId["docker"].Active);
        Assert.True(byId["ollama"].Active);

        Assert.False(byId.ContainsKey("aws-cli"));
        Assert.False(byId.ContainsKey("kubectl"));
        Assert.False(byId.ContainsKey("vercel"));
    }

    [Fact]
    public void Active_connectors_sort_before_installed_only()
    {
        var connectors = new CliScanner(BuildEnv()).Scan();
        int firstInactive = connectors.ToList().FindIndex(c => !c.Active);
        Assert.True(firstInactive > 0);
        Assert.All(connectors.Skip(firstInactive), c => Assert.False(c.Active));
        Assert.All(connectors.Take(firstInactive), c => Assert.True(c.Active));
    }

    [Fact]
    public void Connector_metadata_never_leaks_secret_material()
    {
        var connectors = new CliScanner(BuildEnv()).Scan();
        var serialized = System.Text.Json.JsonSerializer.Serialize(connectors);

        Assert.DoesNotContain("gho_SUPERSECRET", serialized);
        Assert.DoesNotContain("1//REFRESHSECRET", serialized);
        Assert.DoesNotContain("sk-ant-SECRET", serialized);
        Assert.DoesNotContain("SQLite format 3", serialized);
    }

    [Fact]
    public void Empty_machine_has_no_connectors()
    {
        var env = new FakeScanEnvironment();
        env.Folders[Environment.SpecialFolder.UserProfile.ToString()] = Home;
        env.Folders[Environment.SpecialFolder.ApplicationData.ToString()] = AppData;
        env.Folders[Environment.SpecialFolder.LocalApplicationData.ToString()] = LocalAppData;
        Assert.Empty(new CliScanner(env).Scan());
    }

    [Fact]
    public void Malformed_config_files_do_not_throw()
    {
        var env = new FakeScanEnvironment();
        env.Folders[Environment.SpecialFolder.UserProfile.ToString()] = Home;
        env.Folders[Environment.SpecialFolder.ApplicationData.ToString()] = AppData;
        env.Folders[Environment.SpecialFolder.LocalApplicationData.ToString()] = LocalAppData;
        env.Executables["firebase"] = @"C:\npm\firebase.cmd";
        env.Executables["claude"] = @"C:\claude.exe";
        env.Executables["gh"] = @"C:\gh.exe";
        env.Files[Path.Combine(Home, ".config", "configstore", "firebase-tools.json")] = "{ not json";
        env.Files[Path.Combine(Home, ".claude", ".credentials.json")] = "{}";
        env.Files[Path.Combine(Home, ".claude.json")] = "not json either";
        env.Files[Path.Combine(AppData, "GitHub CLI", "hosts.yml")] = "";

        var connectors = new CliScanner(env).Scan();
        Assert.Equal(3, connectors.Count);
        Assert.All(connectors, c => Assert.False(c.Active));
    }

    [Fact]
    public void Scanner_report_counts_are_consistent()
    {
        var report = new KeyViewScanner(BuildEnv()).Scan();
        Assert.Equal(report.Keys.Count, report.ActiveKeyCount);
        Assert.Equal(report.Keys.Count(k => k.Category == KeyView.Core.Models.KeyCategory.Ai), report.AiKeyCount);
        Assert.Equal(report.Connectors.Count(c => c.Active), report.ActiveConnectorCount);
        Assert.Equal(report.Connectors.Count, report.InstalledConnectorCount);
    }
}
