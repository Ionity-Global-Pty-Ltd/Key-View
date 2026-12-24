using System.Drawing.Imaging;
using KeyView.App.UI;
using KeyView.Core.Models;
using KeyView.Core.Scanning;

namespace KeyView.App;

/// <summary>
/// Offline preview / smoke-test renderer (--preview &lt;dir&gt;): paints the orb, panel (list, detail,
/// dropdown filter) and About card with clearly-labelled sample data into PNG screenshots without
/// touching the real environment.
/// </summary>
internal static class PreviewRenderer
{
    public static void Render(string outputDir)
    {
        Directory.CreateDirectory(outputDir);

        var report = SampleReport();
        var orb = new OrbForm(new Point(0, 0)) { TopMost = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000) };
        orb.SetReport(report);
        RenderForm(orb, Path.Combine(outputDir, "orb.png"));
        orb.Close();

        var panel = new PanelForm { TopMost = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000) };
        panel.SetReport(report);
        RenderForm(panel, Path.Combine(outputDir, "panel-keys.png"));
        panel.SetSelection(itemIndex: 0, cliIndex: 0);
        RenderForm(panel, Path.Combine(outputDir, "panel-detail.png"));
        panel.SetFilterForPreview(PanelForm.KeyFilterName.All, openMenu: true);
        RenderForm(panel, Path.Combine(outputDir, "panel-filter.png"));
        panel.SetFilterForPreview(PanelForm.KeyFilterName.AiFootprint, openMenu: false);
        RenderForm(panel, Path.Combine(outputDir, "panel-ai.png"));
        panel.CloseForExit();

        var about = new AboutForm { TopMost = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000) };
        RenderForm(about, Path.Combine(outputDir, "about.png"));
        about.Close();
    }

    private static void RenderForm(Form form, string path)
    {
        form.Show();
        Application.DoEvents();
        using var bmp = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
        bmp.Save(path, ImageFormat.Png);
        form.Hide();
    }

    private static ScanReport SampleReport()
    {
        var now = DateTimeOffset.Now;
        var keys = new List<KeyFinding>
        {
            new("OPENAI_API_KEY", KeyCategory.Ai, KeyScope.User, EnvironmentKeyScanner.UserSource, 51, "a1b2c3d4", "OpenAI"),
            new("ANTHROPIC_API_KEY", KeyCategory.Ai, KeyScope.User, EnvironmentKeyScanner.UserSource, 108, "7c9e2f10", "Anthropic"),
            new("GEMINI_API_KEY", KeyCategory.Ai, KeyScope.Machine, EnvironmentKeyScanner.MachineSource, 39, "4d5f8a21", "Google Gemini"),
            new("INOT_MCP_TOKEN", KeyCategory.Environment, KeyScope.User, EnvironmentKeyScanner.UserSource, 64, "693aea5a", null),
        };

        var sshKeys = new List<SshKeyFinding>
        {
            new("id_ed25519", "Ed25519", HasPrivateKey: true, HasPublicKey: true, Comment: "you@workstation",
                Fingerprint: "SHA256:4mJ8s0Kx2fYq1v9bZ7cQeWnL3pRt6uHc8aDg", Path: @"C:\Users\you\.ssh\id_ed25519",
                Modified: now.AddDays(-34), Encrypted: false, Detail: "Ed25519 private key (unencrypted) · public key present"),
            new("id_rsa", "RSA", HasPrivateKey: true, HasPublicKey: true, Comment: "deploy@ci",
                Fingerprint: "SHA256:9Xk2wPq7Lm4vT1nR8sB6yJ3cF0hZaE5uGd2o", Path: @"C:\Users\you\.ssh\id_rsa",
                Modified: now.AddDays(-120), Encrypted: true, Detail: "RSA private key (encrypted) · public key present"),
        };

        var certs = new List<CertificateFinding>
        {
            new("api.example.com", "CN=api.example.com, O=Example", "CN=R11, O=Let's Encrypt", "9F3A7C21D4E8B6051A2C3D4E5F60718293A4B5C6",
                now.AddDays(-60), now.AddDays(47), HasPrivateKey: true, "Windows certificate store", @"CurrentUser\My", "X.509", false, 47,
                "Personal certificate · includes private key · 47 days left"),
            new("bundle.pfx", "(PKCS#12 container)", "—", "", null, null, HasPrivateKey: true, "Certificate file",
                @"C:\Users\you\Desktop\bundle.pfx", "PKCS#12", false, null,
                "PKCS#12 bundle — listed without being unlocked."),
        };

        var envFiles = new List<EnvironmentFileFinding>
        {
            new(".env", @"C:\Users\you\projects\shop\.env", @"C:\Users\you\projects\shop", 6,
                new[] { "OPENAI_API_KEY", "DATABASE_URL", "STRIPE_SECRET_KEY", "REDIS_URL", "APP_ENV", "PORT" }, now.AddDays(-2),
                "6 variables · names only, values never stored"),
        };

        var connectors = new List<CliConnector>
        {
            new("github-cli", "GitHub CLI", "Source Control", true, true, @"C:\Program Files\GitHub CLI\gh.exe", "Signed in as your-github-user", "your-github-user", @"C:\Users\you\AppData\Roaming\GitHub CLI\hosts.yml", "gh stores its session token in hosts.yml for the signed-in accounts."),
            new("firebase", "Firebase CLI", "Cloud & Deploy", true, true, @"C:\Users\you\AppData\Roaming\npm\firebase.cmd", "Signed in as you@example.com", "you@example.com", @"C:\Users\you\.config\configstore\firebase-tools.json", "Firebase CLI holds a refresh token for the signed-in Google account."),
            new("gcloud", "Google Cloud SDK", "Cloud & Deploy", true, true, @"C:\Program Files (x86)\Google\Cloud SDK\bin\gcloud.cmd", "Signed in as you@example.com", "you@example.com", @"C:\Users\you\AppData\Roaming\gcloud\credentials.db", "gcloud stores OAuth credentials in credentials.db under AppData\\Roaming."),
            new("claude-code", "Claude Code", "AI & Agents", true, true, @"C:\Users\you\.local\bin\claude.exe", "Signed in as you@example.com", "you@example.com", @"C:\Users\you\.claude\.credentials.json", "Claude Code credentials file found (contents not read)."),
            new("ollama", "Ollama", "AI & Agents", true, true, @"C:\Users\you\AppData\Local\Programs\Ollama\ollama.exe", "Local runtime ready", null, @"C:\Users\you\.ollama", "Local model store found in ~/.ollama."),
            new("docker", "Docker", "Containers", true, false, @"C:\Program Files\Docker\Docker\resources\bin\docker.exe", "Installed — default configuration", null, @"C:\Users\you\.docker\config.json", "No Docker client configuration found."),
            new("aws-cli", "AWS CLI", "Cloud & Deploy", true, false, @"C:\Program Files\Amazon\AWSCLIV2\aws.exe", "Installed — no credentials configured", null, @"C:\Users\you\.aws\config", "No AWS credentials file or environment key found."),
            new("npm", "npm", "Packages", true, false, @"C:\Program Files\nodejs\npm.cmd", "Installed — no registry token", null, @"C:\Users\you\.npmrc", "No npm registry auth token found."),
        };

        var services = new List<LocalServiceFinding>
        {
            new("svc:11434", 11434, "Loopback", "127.0.0.1", "Ollama", "Ollama local AI runtime API (localhost)", true, false, true, "http://localhost:11434/"),
            new("svc:5173", 5173, "Loopback", "127.0.0.1, ::1", "Vite dev server", "Vite dev server (port 5173)", true, false, true, "http://localhost:5173/"),
            new("svc:5432", 5432, "Loopback", "127.0.0.1", "PostgreSQL", "PostgreSQL database server (port 5432)", true, false, false, "tcp://127.0.0.1:5432"),
            new("svc:445", 445, "All interfaces", "0.0.0.0, ::", "SMB", "Windows file sharing / SMB (system)", false, true, false, "tcp://127.0.0.1:445"),
        };

        var log = new List<ActivityEvent>
        {
            new(now.AddMinutes(-1), "CLI", "CONNECTED", "GitHub CLI", "connected", "Signed in as your-github-user · GitHub CLI\\hosts.yml", 4620, true),
            new(now.AddMinutes(-2), "AI", "DETECTED", "OPENAI_API_KEY", "Ai", "ai key · User scope · OpenAI · fingerprint a1b2c3d4", 4620, true),
            new(now.AddMinutes(-3), "LOCAL", "OPENED", "localhost:11434", "localhost", "Ollama · 127.0.0.1 · Ollama local AI runtime API (localhost)", 3600, true),
            new(now.AddMinutes(-4), "SSH", "DETECTED", "id_ed25519", "private · unencrypted", "Ed25519 · SHA256:4mJ8s0Kx2fYq1v9bZ7cQeWnL3pRt6uHc8aDg · you@workstation", 176400, true),
            new(now.AddMinutes(-5), "CERT", "DETECTED", "api.example.com", "valid · 47d left", "api.example.com · Windows certificate store · expires 2027-02-06", 259200, true),
            new(now.AddMinutes(-6), "CLI", "DISCONNECTED", "Docker", "gone", "Configured — registries/contexts present", 900, false),
            new(now.AddMinutes(-7), "NET", "ONLINE", "Network access", "online", "Network interface available — localhost services work with or without it", 7200, true),
        };

        var aiTools = new List<AiToolFinding>
        {
            new("claude-code", "Claude Code", "Assistant CLI", true, false, @"C:\Users\you\.local\bin\claude.exe", "Anthropic Claude Code terminal assistant"),
            new("cursor", "Cursor", "IDE / Agent", true, false, @"C:\Users\you\.cursor", "Cursor AI code editor"),
            new("ollama", "Ollama", "Local runtime", true, true, @"C:\Users\you\AppData\Local\Programs\Ollama\ollama.exe", "Local AI runtime — models: llama3:8b, qwen2.5-coder:7b"),
            new("key:OPENAI_API_KEY", "Key · OpenAI", "Provider key", true, false, "HKCU\\Environment", "OPENAI_API_KEY · User scope · fingerprint a1b2c3d4"),
        };

        var baseReport = new ScanReport(now, keys, connectors)
        {
            SshKeys = sshKeys,
            Certificates = certs,
            EnvironmentFiles = envFiles,
            Services = services,
            NetworkAvailable = true,
            ActivityLog = log,
            AiTools = aiTools,
        };
        var posture = PostureEvaluator.Evaluate(baseReport, now);
        return baseReport with { Posture = posture };
    }
}
