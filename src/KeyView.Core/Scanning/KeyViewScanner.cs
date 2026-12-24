using System.Text.Json;
using System.Text.Json.Serialization;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>Orchestrates a full Key-View smart scan (environment keys, SSH keys, certificates, .env files,
/// localhost services, network availability, CLI connectors and the persistent activity log).</summary>
public sealed class KeyViewScanner
{
    private readonly IScanEnvironment _env;
    private readonly bool _scanSystemCertificateStore;
    private readonly ActivityLogService _activity;

    public KeyViewScanner() : this(new WindowsScanEnvironment()) { }

    public KeyViewScanner(IScanEnvironment env, bool scanSystemCertificateStore = true, string? historyDirectory = null)
    {
        _env = env;
        _scanSystemCertificateStore = scanSystemCertificateStore;
        _activity = new ActivityLogService(historyDirectory);
    }

    public ScanReport Scan()
    {
        var keys = new EnvironmentKeyScanner(_env).Scan();
        var connectors = new CliScanner(_env).Scan();
        var sshKeys = SafeScan(() => new SshKeyScanner(_env).Scan(), Array.Empty<SshKeyFinding>());
        var certificates = SafeScan(() => new CertificateScanner(_env, _scanSystemCertificateStore).Scan(), Array.Empty<CertificateFinding>());
        var envFiles = SafeScan(() => new EnvironmentFileScanner(_env).Scan(), Array.Empty<EnvironmentFileFinding>());

        var serviceScanner = new LocalServiceScanner();
        var services = SafeScan(() => serviceScanner.Scan(), Array.Empty<LocalServiceFinding>());
        var now = DateTimeOffset.Now;

        var report = new ScanReport(now, keys, connectors)
        {
            SshKeys = sshKeys,
            Certificates = certificates,
            EnvironmentFiles = envFiles,
            Services = services,
            NetworkAvailable = serviceScanner.HasNetworkAccess,
        };

        // Trending additions: Shadow-AI footprint + security/hygiene posture score
        var aiTools = SafeScan(() => new AiFootprintScanner(_env).Scan(report), Array.Empty<AiToolFinding>());
        var reportWithAi = report with { AiTools = aiTools };
        PostureReport? posture = null;
        try { posture = PostureEvaluator.Evaluate(reportWithAi, now); } catch { posture = null; }
        var reportWithPosture = reportWithAi with { Posture = posture };

        var log = SafeScan(() => _activity.Apply(reportWithPosture, now), Array.Empty<ActivityEvent>());
        return reportWithPosture with { ActivityLog = log };
    }

    private static IReadOnlyList<T> SafeScan<T>(Func<IReadOnlyList<T>> scan, IReadOnlyList<T> fallback)
    {
        try { return scan(); }
        catch { return fallback; }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string ToJson(ScanReport report) => JsonSerializer.Serialize(report, JsonOptions);
}
