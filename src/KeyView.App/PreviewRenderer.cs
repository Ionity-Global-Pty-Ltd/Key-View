using System.Drawing.Imaging;
using KeyView.App.UI;
using KeyView.Core.Models;
using KeyView.Core.Scanning;

namespace KeyView.App;

/// <summary>
/// Offline preview / smoke-test renderer (--preview &lt;dir&gt;): paints the orb, panel and About card
/// with clearly-labelled sample data into PNG screenshots without touching the real environment.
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
        panel.SetSelection(keyIndex: 0, cliIndex: 0);
        RenderForm(panel, Path.Combine(outputDir, "panel-detail.png"));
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
        var keys = new List<KeyFinding>
        {
            new("OPENAI_API_KEY", KeyCategory.Ai, KeyScope.User, EnvironmentKeyScanner.UserSource, 51, "a1b2c3d4", "OpenAI"),
            new("ANTHROPIC_API_KEY", KeyCategory.Ai, KeyScope.User, EnvironmentKeyScanner.UserSource, 108, "7c9e2f10", "Anthropic"),
            new("GEMINI_API_KEY", KeyCategory.Ai, KeyScope.Machine, EnvironmentKeyScanner.MachineSource, 39, "4d5f8a21", "Google Gemini"),
            new("INOT_MCP_TOKEN", KeyCategory.Other, KeyScope.User, EnvironmentKeyScanner.UserSource, 64, "693aea5a", null),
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

        return new ScanReport(DateTimeOffset.Now, keys, connectors);
    }
}
