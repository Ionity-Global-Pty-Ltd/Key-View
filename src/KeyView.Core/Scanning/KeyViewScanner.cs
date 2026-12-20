using System.Text.Json;
using System.Text.Json.Serialization;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>Orchestrates a full Key-View scan (environment keys + CLI connectors).</summary>
public sealed class KeyViewScanner
{
    private readonly IScanEnvironment _env;

    public KeyViewScanner() : this(new WindowsScanEnvironment()) { }

    public KeyViewScanner(IScanEnvironment env) => _env = env;

    public ScanReport Scan()
    {
        var keys = new EnvironmentKeyScanner(_env).Scan();
        var connectors = new CliScanner(_env).Scan();
        return new ScanReport(DateTimeOffset.Now, keys, connectors);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string ToJson(ScanReport report) => JsonSerializer.Serialize(report, JsonOptions);
}
