using System.Text.Json;
using KeyView.Core.Intelligence;
using KeyView.Core.Models;
using KeyView.Core.Scanning;
using KeyView.Mcp;

namespace KeyView.Core.Tests;

public class NeuromathwayTests
{
    [Fact]
    public void Popia_deidentifier_strips_pii_and_secrets_while_keeping_localhost()
    {
        var raw = $"User alice@example.com (+27 64 699 9877, ID 9003135105083) at C:\\Users\\Alice\\repo with {Fixtures.Tok("gh", "p_", Fixtures.Body)} on 192.168.1.44 and 127.0.0.1";
        var clean = PopiaDeidentifier.Deidentify(raw);

        Assert.DoesNotContain("alice@example.com", clean);
        Assert.DoesNotContain("9003135105083", clean);
        Assert.DoesNotContain("699 9877", clean);
        Assert.DoesNotContain("Alice", clean);
        Assert.DoesNotContain("192.168.1.44", clean);
        Assert.Contains("127.0.0.1", clean);
        Assert.Contains("[EMAIL]", clean);
        Assert.Contains("[SECRET]", clean);
        Assert.Contains("[SA_ID]", clean);
        Assert.Contains("[PHONE]", clean);
        Assert.Contains("[IP]", clean);
        Assert.False(PopiaDeidentifier.ContainsPiiOrSecret(clean));
    }

    [Fact]
    public void Neuromathway_gat_ranks_and_links_entities_with_context_boost()
    {
        var now = DateTimeOffset.Now;
        var report = new ScanReport(now,
            new[]
            {
                new KeyFinding("OPENAI_API_KEY", KeyCategory.Ai, KeyScope.User, EnvironmentKeyScanner.UserSource, 51, "a1b2c3d4", "OpenAI"),
            },
            new[]
            {
                new CliConnector("ollama", "Ollama", "AI & Agents", true, true, "ollama", "Local runtime ready", null, "/home/u/.ollama", "ready"),
                new CliConnector("github-cli", "GitHub CLI", "Source Control", true, true, "gh", "Signed in", "me", "hosts.yml", "signed in"),
            })
        {
            SshKeys = new[] { new SshKeyFinding("id_ed25519", "Ed25519", true, true, "me@pc", "SHA256:x", "/h/.ssh/id_ed25519", now, false, "unencrypted") },
            Services = new[] { new LocalServiceFinding("svc:11434", 11434, "Loopback", "127.0.0.1", "Ollama", "Ollama API", true, false, true, "http://localhost:11434/") },
            AiTools = new[]
            {
                new AiToolFinding("ollama", "Ollama", "Local runtime", true, true, "ollama", "models: llama3:8b"),
                new AiToolFinding("key:OPENAI_API_KEY", "Key · OpenAI", "Provider key", true, false, "HKCU\\Environment", "OpenAI"),
            },
            NetworkAvailable = true,
        };
        report = report with { Posture = PostureEvaluator.Evaluate(report, now) };

        var summary = NeuromathwayEngine.Analyze(report, contextHint: "ollama shadow-ai localhost");
        Assert.True(summary.NodeCount >= 6);
        Assert.True(summary.EdgeCount >= 3);
        Assert.True(summary.LatencyMs < 500);
        Assert.NotEmpty(summary.TopInsights);
        Assert.Contains(summary.TopInsights, i => i.NodeId == "ai:ollama" && i.RelatedNodes.Count >= 2);
    }

    [Fact]
    public void Sft_export_writes_deidentified_jsonl_and_mcp_exposes_neuromathway()
    {
        var dir = Path.Combine(Path.GetTempPath(), "kv-sft-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var now = DateTimeOffset.Now;
            var report = new ScanReport(now,
                new[] { new KeyFinding("OPENAI_API_KEY", KeyCategory.Ai, KeyScope.Machine, EnvironmentKeyScanner.MachineSource, 51, "a1b2c3d4", "OpenAI") },
                Array.Empty<CliConnector>())
            {
                AiTools = new[] { new AiToolFinding("ollama", "Ollama", "Local runtime", true, true, "ollama", "ready") },
                NetworkAvailable = true,
            };
            report = report with { Posture = PostureEvaluator.Evaluate(report, now) };

            var (path, count) = NeuromathwayEngine.ExportDeidentifiedSftDataset(report, dir);
            Assert.True(File.Exists(path));
            Assert.Equal(2, count);
            var text = File.ReadAllText(path);
            Assert.Contains("ionity-sft-lora-v1", text);
            Assert.Contains("POPIA De-Identified", text);
            Assert.False(PopiaDeidentifier.ContainsPiiOrSecret(text));

            using var resp = JsonDocument.Parse(McpHandler.HandleLine("{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"tools/call\",\"params\":{\"name\":\"keyview_neuromathway\"}}", () => report)!);
            var payload = resp.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
            Assert.Contains("Neuromathway", payload);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
