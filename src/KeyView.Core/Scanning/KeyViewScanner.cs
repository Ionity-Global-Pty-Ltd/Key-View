using System.Text.Json;
using System.Text.Json.Serialization;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>Orchestrates a full Key-View smart scan (environment keys, SSH keys, certificates, .env files, CLI connectors).</summary>
public sealed class KeyViewScanner
{
    private readonly IScanEnvironment _env;
    private readonly bool _scanSystemCertificateStore;

    public KeyViewScanner() : this(new WindowsScanEnvironment()) { }

    public KeyViewScanner(IScanEnvironment env, bool scanSystemCertificateStore = true)
    {
        _env = env;
        _scanSystemCertificateStore = scanSystemCertificateStore;
    }

    public ScanReport Scan()
    {
        var keys = new EnvironmentKeyScanner(_env).Scan();
        var connectors = new CliScanner(_env).Scan();
        var sshKeys = SafeScan(() => new SshKeyScanner(_env).Scan(), Array.Empty<SshKeyFinding>());
        var certificates = SafeScan(() => new CertificateScanner(_env, _scanSystemCertificateStore).Scan(), Array.Empty<CertificateFinding>());
        var envFiles = SafeScan(() => new EnvironmentFileScanner(_env).Scan(), Array.Empty<EnvironmentFileFinding>());

        return new ScanReport(DateTimeOffset.Now, keys, connectors)
        {
            SshKeys = sshKeys,
            Certificates = certificates,
            EnvironmentFiles = envFiles,
        };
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
