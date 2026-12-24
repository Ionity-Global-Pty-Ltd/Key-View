namespace KeyView.Core.Models;

/// <summary>Broad grouping of an active environment key or detected secret.</summary>
public enum KeyCategory
{
    Ai,
    Cloud,
    DevOps,
    Payments,
    Messaging,
    Database,
    Environment,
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

/// <summary>Metadata about an SSH key pair discovered in ~/.ssh (private key material is never kept).</summary>
public sealed record SshKeyFinding(
    string Name,
    string Algorithm,
    bool HasPrivateKey,
    bool HasPublicKey,
    string? Comment,
    string Fingerprint,
    string Path,
    DateTimeOffset Modified,
    bool Encrypted,
    string Detail);

/// <summary>Metadata about a certificate found in the user's certificate store or as a local file.</summary>
public sealed record CertificateFinding(
    string Name,
    string Subject,
    string Issuer,
    string Thumbprint,
    DateTimeOffset? NotBefore,
    DateTimeOffset? NotAfter,
    bool HasPrivateKey,
    string Source,
    string Location,
    string Format,
    bool IsExpired,
    int? DaysRemaining,
    string Detail);

/// <summary>An environment file (.env / .env.*) found in common project locations. Values are never read.</summary>
public sealed record EnvironmentFileFinding(
    string Name,
    string Path,
    string Directory,
    int VariableCount,
    IReadOnlyList<string> VariableNames,
    DateTimeOffset Modified,
    string Detail);

/// <summary>A locally hosted / listening TCP service (localhost dev server, database, AI runtime, …).</summary>
public sealed record LocalServiceFinding(
    string Id,
    int Port,
    string Bind,
    string Addresses,
    string Service,
    string Description,
    bool IsLoopbackOnly,
    bool IsExposedToNetwork,
    bool HttpLikely,
    string Url);

/// <summary>One line of the Key-View activity log (status, uptime and connection description).</summary>
public sealed record ActivityEvent(
    DateTimeOffset Timestamp,
    string Kind,
    string Action,
    string Name,
    string Status,
    string Description,
    long UptimeSeconds,
    bool Active);

/// <summary>An AI coding assistant, local AI runtime, provider key or AI service found on the machine (Shadow AI footprint).</summary>
public sealed record AiToolFinding(
    string Id,
    string Name,
    string Category,
    bool Present,
    bool Running,
    string? Path,
    string Detail);

/// <summary>One posture rule finding (risk / hygiene) with its score deduction.</summary>
public sealed record PostureFinding(
    string Rule,
    string Severity,
    int Deduction,
    string Title,
    string Detail);

/// <summary>Overall security & hygiene posture for the machine (0–100 score, A–F grade, findings and fixes).</summary>
public sealed record PostureReport(
    int Score,
    string Grade,
    string Headline,
    IReadOnlyList<PostureFinding> Findings,
    IReadOnlyList<string> Recommendations);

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
    public IReadOnlyList<SshKeyFinding> SshKeys { get; init; } = Array.Empty<SshKeyFinding>();
    public IReadOnlyList<CertificateFinding> Certificates { get; init; } = Array.Empty<CertificateFinding>();
    public IReadOnlyList<EnvironmentFileFinding> EnvironmentFiles { get; init; } = Array.Empty<EnvironmentFileFinding>();
    public IReadOnlyList<LocalServiceFinding> Services { get; init; } = Array.Empty<LocalServiceFinding>();
    public IReadOnlyList<ActivityEvent> ActivityLog { get; init; } = Array.Empty<ActivityEvent>();
    public IReadOnlyList<AiToolFinding> AiTools { get; init; } = Array.Empty<AiToolFinding>();
    public PostureReport? Posture { get; init; }
    public bool NetworkAvailable { get; init; } = true;

    public int AiToolCount => AiTools.Count(t => t.Present);

    public int ActiveKeyCount => Keys.Count;
    public int AiKeyCount => Keys.Count(k => k.Category == KeyCategory.Ai);
    public int SshKeyCount => SshKeys.Count;
    public int CertificateCount => Certificates.Count;
    public int EnvironmentFileCount => EnvironmentFiles.Count;
    public int LocalServiceCount => Services.Count;

    /// <summary>Everything the orb counts: environment keys + SSH keys + certificates + environment files.</summary>
    public int TotalCredentialCount => Keys.Count + SshKeys.Count + Certificates.Count + EnvironmentFiles.Count;

    public int ActiveConnectorCount => Connectors.Count(c => c.Active);
    public int InstalledConnectorCount => Connectors.Count(c => c.Installed);
}
