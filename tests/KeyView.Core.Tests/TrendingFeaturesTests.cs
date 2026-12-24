using System.Net;
using System.Text.Json;
using KeyView.Core.Models;
using KeyView.Core.Reporting;
using KeyView.Core.Scanning;
using KeyView.Mcp;

namespace KeyView.Core.Tests;

public class TrendingFeaturesTests
{
    private static ScanReport CleanReport() => new(DateTimeOffset.Now, Array.Empty<KeyFinding>(), Array.Empty<CliConnector>())
    {
        NetworkAvailable = true,
    };

    [Fact]
    public void Clean_machine_scores_100_grade_A()
    {
        var p = PostureEvaluator.Evaluate(CleanReport(), DateTimeOffset.Now);
        Assert.Equal(100, p.Score);
        Assert.Equal("A", p.Grade);
        Assert.Empty(p.Findings);
    }

    [Fact]
    public void Posture_deducts_for_risky_configuration()
    {
        var now = DateTimeOffset.Now;
        var report = new ScanReport(now,
            new[]
            {
                new KeyFinding("SHARED_API_KEY", KeyCategory.Environment, KeyScope.Machine, EnvironmentKeyScanner.MachineSource, 30, "abcd1234", "High-entropy token"),
            },
            Array.Empty<CliConnector>())
        {
            SshKeys = new[] { new SshKeyFinding("id_rsa", "RSA", true, true, null, "SHA256:x", "/h/.ssh/id_rsa", now, Encrypted: false, "RSA") },
            Certificates = new[]
            {
                new CertificateFinding("old.example", "CN=old", "CN=CA", "AA", now.AddYears(-2), now.AddDays(-5), false, "store", "CurrentUser\\My", "X.509", true, 0, "expired"),
                new CertificateFinding("soon.example", "CN=soon", "CN=CA", "BB", now.AddYears(-1), now.AddDays(10), false, "store", "CurrentUser\\My", "X.509", false, 10, "expiring"),
            },
            Services = new[] { new LocalServiceFinding("svc:445", 445, "All interfaces", "0.0.0.0", "SMB", "file sharing", false, true, false, "tcp://127.0.0.1:445") },
            EnvironmentFiles = new[] { new EnvironmentFileFinding(".env", "/p/.env", "/p", 2, new[] { "OPENAI_API_KEY", "PORT" }, now, "2 vars") },
            AiTools = new[] { new AiToolFinding("claude-code", "Claude Code", "Assistant CLI", true, false, "/bin/claude", "desc") },
            NetworkAvailable = true,
        };
        // need an AI key for the AI governance note
        report = report with
        {
            Keys = report.Keys.Append(new KeyFinding("OPENAI_API_KEY", KeyCategory.Ai, KeyScope.User, EnvironmentKeyScanner.UserSource, 50, "1234abcd", "OpenAI")).ToList(),
        };

        var p = PostureEvaluator.Evaluate(report, now);

        // Deductions: machine -12, unclassified -4, ssh -10, expired -12, expiring -6, exposed risky -14, envfile -4 = -62
        Assert.Equal(38, p.Score);
        Assert.Equal("F", p.Grade);
        Assert.Contains(p.Findings, f => f.Rule == "machine-scope-secrets" && f.Deduction == 12);
        Assert.Contains(p.Findings, f => f.Rule == "ssh-unencrypted" && f.Deduction == 10);
        Assert.Contains(p.Findings, f => f.Rule == "cert-expired" && f.Deduction == 12);
        Assert.Contains(p.Findings, f => f.Rule == "cert-expiring" && f.Deduction == 6);
        Assert.Contains(p.Findings, f => f.Rule == "exposed-services" && f.Deduction == 14);
        Assert.Contains(p.Findings, f => f.Rule == "env-files" && f.Deduction == 4);
        Assert.Contains(p.Findings, f => f.Rule == "ai-governance" && f.Deduction == 0);
        Assert.True(p.Recommendations.Count >= 4);
        Assert.Equal(p.Findings.OrderByDescending(f => f.Deduction).Select(f => f.Rule), p.Findings.Select(f => f.Rule));
    }

    [Fact]
    public void Ai_footprint_detects_tools_runtimes_models_keys_and_services()
    {
        var env = new FakeScanEnvironment();
        const string home = @"C:\Users\tester";
        env.Folders[Environment.SpecialFolder.UserProfile.ToString()] = home;
        env.Folders[Environment.SpecialFolder.ApplicationData.ToString()] = Path.Combine(home, "AppData", "Roaming");
        env.Folders[Environment.SpecialFolder.LocalApplicationData.ToString()] = Path.Combine(home, "AppData", "Local");
        env.Executables["claude"] = @"C:\bin\claude.exe";
        env.Executables["ollama"] = @"C:\bin\ollama.exe";
        env.Dirs.Add(Path.Combine(home, ".cursor"));
        env.Dirs.Add(Path.Combine(home, ".vscode", "extensions", "github.copilot-chat-0.20.0"));
        env.Files[Path.Combine(home, ".vscode", "extensions", "github.copilot-chat-0.20.0", "package.json")] = "{}";
        env.Files[Path.Combine(home, ".ollama", "models", "manifests", "registry.ollama.ai", "library", "llama3", "8b")] = "{}";
        env.Files[Path.Combine(home, ".ollama", "models", "manifests", "registry.ollama.ai", "library", "qwen2.5-coder", "7b")] = "{}";

        var services = new[] { new LocalServiceFinding("svc:11434", 11434, "Loopback", "127.0.0.1", "Ollama", "Ollama", true, false, true, "http://localhost:11434/") };
        var keys = new[] { new KeyFinding("OPENAI_API_KEY", KeyCategory.Ai, KeyScope.User, EnvironmentKeyScanner.UserSource, 51, "a1b2c3d4", "OpenAI") };
        var report = new ScanReport(DateTimeOffset.Now, keys, Array.Empty<CliConnector>()) { Services = services };

        var tools = new AiFootprintScanner(env).Scan(report);
        var byId = tools.ToDictionary(t => t.Id);

        Assert.True(byId.ContainsKey("claude-code"));
        Assert.Equal("Assistant CLI", byId["claude-code"].Category);
        Assert.True(byId.ContainsKey("cursor"));
        Assert.Equal("IDE / Agent", byId["cursor"].Category);
        Assert.True(byId.ContainsKey("ext-copilot"));
        Assert.True(byId.ContainsKey("ollama"));
        Assert.True(byId["ollama"].Running);
        Assert.Contains("llama3:8b", byId["ollama"].Detail);
        Assert.Contains("qwen2.5-coder:7b", byId["ollama"].Detail);
        Assert.True(byId.ContainsKey("key:OPENAI_API_KEY"));
        Assert.Equal("Provider key", byId["key:OPENAI_API_KEY"].Category);
        Assert.Contains("OpenAI", byId["key:OPENAI_API_KEY"].Name);
    }

    [Fact]
    public void Mcp_handler_speaks_jsonrpc_tools()
    {
        var now = DateTimeOffset.Now;
        var report = new ScanReport(now, Array.Empty<KeyFinding>(), new[] { new CliConnector("git", "Git", "Source Control", true, true, "git", "Configured", "me", "cfg", "detail") })
        {
            SshKeys = Array.Empty<SshKeyFinding>(),
            Certificates = Array.Empty<CertificateFinding>(),
            EnvironmentFiles = Array.Empty<EnvironmentFileFinding>(),
            Services = Array.Empty<LocalServiceFinding>(),
            AiTools = Array.Empty<AiToolFinding>(),
            ActivityLog = Array.Empty<ActivityEvent>(),
            NetworkAvailable = true,
        };
        report = report with { Posture = PostureEvaluator.Evaluate(report, now) };
        ScanReport Scan() => report;

        Assert.Null(McpHandler.HandleLine("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}", Scan));
        Assert.Contains("-32700", McpHandler.HandleLine("not json", Scan));

        using var init = JsonDocument.Parse(McpHandler.HandleLine("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\"}}", Scan)!);
        Assert.Equal("2025-06-18", init.RootElement.GetProperty("result").GetProperty("protocolVersion").GetString());
        Assert.Equal("key-view", init.RootElement.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString());

        using var list = JsonDocument.Parse(McpHandler.HandleLine("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}", Scan)!);
        var names = list.RootElement.GetProperty("result").GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToList();
        Assert.Contains("keyview_scan", names);
        Assert.Contains("keyview_posture", names);
        Assert.Equal(McpHandler.Tools.Length, names.Count);

        using var call = JsonDocument.Parse(McpHandler.HandleLine("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"keyview_posture\"}}", Scan)!);
        var content = call.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        Assert.Contains("\"grade\":\"A\"", content);
        Assert.DoesNotContain("\"value\"", content);

        using var bad = JsonDocument.Parse(McpHandler.HandleLine("{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"nope\"}}", Scan)!);
        Assert.True(bad.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());

        using var unknown = JsonDocument.Parse(McpHandler.HandleLine("{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"bogus\"}", Scan)!);
        Assert.Equal(-32601, unknown.RootElement.GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public void Report_writer_builds_sanitised_markdown()
    {
        var now = DateTimeOffset.Now;
        var r = new ScanReport(now,
            new[] { new KeyFinding("OPENAI_API_KEY", KeyCategory.Ai, KeyScope.User, EnvironmentKeyScanner.UserSource, 51, "a1b2c3d4", "OpenAI") },
            Array.Empty<CliConnector>())
        {
            SshKeys = new[] { new SshKeyFinding("id_ed25519", "Ed25519", true, true, "me@pc", "SHA256:abc", "/h/.ssh/id_ed25519", now, false, "d") },
            Services = new[] { new LocalServiceFinding("svc:11434", 11434, "Loopback", "127.0.0.1", "Ollama", "Ollama API", true, false, true, "http://localhost:11434/") },
            AiTools = new[] { new AiToolFinding("ollama", "Ollama", "Local runtime", true, true, "ollama", "models: llama3:8b") },
            NetworkAvailable = true,
        };
        r = r with { Posture = PostureEvaluator.Evaluate(r, now) };

        var md = ReportWriter.BuildMarkdown(r);
        Assert.Contains("# Key-View by Ionity Global", md);
        Assert.Contains("## Posture", md);
        Assert.Contains("## AI Footprint", md);
        Assert.Contains("localhost:11434", md.Replace("http://", ""));
        Assert.Contains("a1b2c3d4", md);
        Assert.DoesNotContain("\"value\"", md);
        Assert.DoesNotContain("sk-", md);
    }
}
