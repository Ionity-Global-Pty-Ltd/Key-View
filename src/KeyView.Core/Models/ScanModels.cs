namespace KeyView.Core.Models;

/// <summary>Broad grouping of an active environment key.</summary>
public enum KeyCategory
{
    Ai,
    Cloud,
    DevOps,
    Payments,
    Messaging,
    Other,
}

/// <summary>Where an environment variable is persisted / visible from.</summary>
public enum KeyScope
{
    /// <summary>Stored for the current user (HKCU\Environment).</summary>
    User,
    /// <summary>Stored machine-wide (HKLM ...\Session Manager\Environment).</summary>
    Machine,
    /// <summary>Only present in the current process environment (session only).</summary>
    Session,
}

/// <summary>
/// Metadata about an active environment key. The secret value is NEVER stored on this record —
/// only its length and a short SHA-256 fingerprint used to tell keys apart.
/// </summary>
public sealed record KeyFinding(
    string Name,
    KeyCategory Category,
    KeyScope Scope,
    string Source,
    int ValueLength,
    string Fingerprint,
    string? Provider);

/// <summary>A command-line AI / cloud connector detected on the machine.</summary>
public sealed record CliConnector(
    string Id,
    string Name,
    string Category,
    bool Installed,
    bool Active,
    string? ExecutablePath,
    string Status,
    string? Account,
    string? ConfigPath,
    string Detail);

/// <summary>Result of one local Key-View scan.</summary>
public sealed record ScanReport(
    DateTimeOffset ScannedAt,
    IReadOnlyList<KeyFinding> Keys,
    IReadOnlyList<CliConnector> Connectors)
{
    public int ActiveKeyCount => Keys.Count;
    public int AiKeyCount => Keys.Count(k => k.Category == KeyCategory.Ai);
    public int ActiveConnectorCount => Connectors.Count(c => c.Active);
    public int InstalledConnectorCount => Connectors.Count(c => c.Installed);
}
