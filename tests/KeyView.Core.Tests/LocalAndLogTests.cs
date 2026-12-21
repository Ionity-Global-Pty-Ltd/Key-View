using System.Net;
using KeyView.Core.Models;
using KeyView.Core.Scanning;

namespace KeyView.Core.Tests;

public class LocalServiceScannerTests
{
    [Fact]
    public void Classifies_loopback_exposed_and_known_services()
    {
        var endpoints = new[]
        {
            new IPEndPoint(IPAddress.Loopback, 11434),
            new IPEndPoint(IPAddress.Loopback, 5173),
            new IPEndPoint(IPAddress.IPv6Loopback, 5173),
            new IPEndPoint(IPAddress.Any, 445),
            new IPEndPoint(IPAddress.Loopback, 5432),
            new IPEndPoint(IPAddress.Any, 5432),
            new IPEndPoint(IPAddress.Parse("192.168.1.20"), 8080),
        };
        var scanner = new LocalServiceScanner(() => endpoints, networkAvailable: true);
        var services = scanner.Scan();

        Assert.Equal(5, services.Count);
        var ollama = services.Single(s => s.Port == 11434);
        Assert.Equal("Ollama", ollama.Service);
        Assert.True(ollama.IsLoopbackOnly);
        Assert.False(ollama.IsExposedToNetwork);
        Assert.True(ollama.HttpLikely);
        Assert.Equal("http://localhost:11434/", ollama.Url);

        var vite = services.Single(s => s.Port == 5173);
        Assert.Equal("Vite dev server", vite.Service);
        Assert.True(vite.IsLoopbackOnly);
        Assert.Equal("127.0.0.1, ::1", vite.Addresses);

        var smb = services.Single(s => s.Port == 445);
        Assert.False(smb.IsLoopbackOnly);
        Assert.True(smb.IsExposedToNetwork);
        Assert.Equal("All interfaces", smb.Bind);

        var pg = services.Single(s => s.Port == 5432);
        Assert.True(pg.IsExposedToNetwork); // loopback + 0.0.0.0 binding counts as exposed
        Assert.Equal("PostgreSQL", pg.Service);

        var web = services.Single(s => s.Port == 8080);
        Assert.True(web.IsExposedToNetwork);
        Assert.Equal("192.168.1.20", web.Addresses);
        Assert.True(scanner.HasNetworkAccess);
    }

    [Fact]
    public void Unknown_ports_get_readable_descriptions()
    {
        var scanner = new LocalServiceScanner(() => new[] { new IPEndPoint(IPAddress.Loopback, 34567), new IPEndPoint(IPAddress.Loopback, 60000) }, false);
        var services = scanner.Scan();
        Assert.Equal("Local service :34567", services.Single(s => s.Port == 34567).Service);
        Assert.Contains("Ephemeral", services.Single(s => s.Port == 60000).Description);
        Assert.False(scanner.HasNetworkAccess);
    }
}

public class ActivityLogServiceTests
{
    private static ScanReport Report(string[] keys, string[] activeClis, int[] ports, bool net = true)
    {
        var findings = keys.Select(k => new KeyFinding(k, KeyCategory.Ai, KeyScope.User, EnvironmentKeyScanner.UserSource, 30, "abcd1234", "OpenAI")).ToList();
        var connectors = new List<CliConnector>();
        foreach (var id in new[] { "github-cli", "firebase" })
            connectors.Add(new CliConnector(id, id == "github-cli" ? "GitHub CLI" : "Firebase CLI", "x", true, activeClis.Contains(id), "exe", activeClis.Contains(id) ? "Signed in" : "Installed", "me", "cfg", "detail"));
        var services = ports.Select(p => new LocalServiceFinding($"svc:{p}", p, "Loopback", "127.0.0.1", LocalServiceScanner.Describe(p).Service, LocalServiceScanner.Describe(p).Description, true, false, true, $"http://localhost:{p}/")).ToList();
        return new ScanReport(DateTimeOffset.Now, findings, connectors) { Services = services, NetworkAvailable = net };
    }

    [Fact]
    public void Logs_detected_changed_and_removed_items_with_uptime()
    {
        var dir = Path.Combine(Path.GetTempPath(), "keyview-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var log = new ActivityLogService(dir);
            var t0 = DateTimeOffset.UtcNow;

            var first = log.Apply(Report(new[] { "OPENAI_API_KEY" }, new[] { "github-cli" }, new[] { 11434 }), t0);
            Assert.Contains(first, e => e.Kind == "AI" && e.Action == "DETECTED" && e.Name == "OPENAI_API_KEY");
            Assert.Contains(first, e => e.Kind == "CLI" && e.Action == "CONNECTED" && e.Name == "GitHub CLI");
            Assert.Contains(first, e => e.Kind == "LOCAL" && e.Action == "OPENED" && e.Name == "localhost:11434");
            Assert.Contains(first, e => e.Kind == "NET" && e.Action == "ONLINE");
            Assert.DoesNotContain(first, e => e.Name == "Firebase CLI"); // inactive installs are not logged

            // Nothing changed 10 minutes later → no new events, but uptime in snapshot grows
            var second = log.Apply(Report(new[] { "OPENAI_API_KEY" }, new[] { "github-cli" }, new[] { 11434 }), t0.AddMinutes(10));
            Assert.Equal(first.Count, second.Count);
            var snap = log.Snapshot();
            Assert.True(snap.ContainsKey("svc:11434"));

            // Change: key replaced, firebase connected, localhost closes, network drops
            var third = log.Apply(Report(new[] { "ANTHROPIC_API_KEY" }, new[] { "firebase" }, Array.Empty<int>(), net: false), t0.AddHours(1));
            Assert.Contains(third, e => e.Kind == "CLI" && e.Action == "DISCONNECTED" && e.Name == "GitHub CLI" && e.UptimeSeconds == 3600);
            Assert.Contains(third, e => e.Kind == "CLI" && e.Action == "CONNECTED" && e.Name == "Firebase CLI");
            Assert.Contains(third, e => e.Kind == "LOCAL" && e.Action == "CLOSED" && e.Name == "localhost:11434" && e.UptimeSeconds == 3600);
            Assert.Contains(third, e => e.Kind == "NET" && e.Action == "OFFLINE");
            Assert.Contains(third, e => e.Kind == "AI" && e.Name == "ANTHROPIC_API_KEY" && e.Action == "DETECTED");
            Assert.Contains(third, e => e.Kind == "AI" && e.Name == "OPENAI_API_KEY" && e.Action == "REMOVED");

            // Persistence: a new service instance reads the same ledger/log
            var log2 = new ActivityLogService(dir);
            var fourth = log2.Apply(Report(new[] { "ANTHROPIC_API_KEY" }, new[] { "firebase" }, Array.Empty<int>(), net: false), t0.AddHours(2));
            Assert.Contains(fourth, e => e.Name == "ANTHROPIC_API_KEY");
            Assert.Contains(fourth, e => e.Name == "localhost:11434" && e.Action == "CLOSED"); // history kept
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
