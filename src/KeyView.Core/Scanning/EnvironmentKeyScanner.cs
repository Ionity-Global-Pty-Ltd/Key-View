using System.Security.Cryptography;
using System.Text;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Finds active API / AI / token environment variables across the user, machine and session scopes.
/// Smart detection: a variable is captured when its name looks secret-like OR its value matches a
/// known token shape (e.g. ghp_…, sk_live_…, AIza…, AKIA…, a JWT, a credentialed connection string)
/// OR its name hints at a connection string. Values are read only to verify they are non-empty and
/// to compute a one-way fingerprint; values are never stored on the returned findings.
/// </summary>
public sealed class EnvironmentKeyScanner
{
    public const string UserSource = @"HKCU\Environment";
    public const string MachineSource = @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
    public const string SessionSource = "Process environment (session only)";

    private readonly IScanEnvironment _env;

    public EnvironmentKeyScanner(IScanEnvironment env) => _env = env;

    public IReadOnlyList<KeyFinding> Scan()
    {
        var user = _env.GetEnvironmentVariables(KeyScopeRef.User);
        var machine = _env.GetEnvironmentVariables(KeyScopeRef.Machine);
        var session = _env.GetEnvironmentVariables(KeyScopeRef.Session);

        // Precedence for "where it lives": User > Machine > Session-only.
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in user.Keys) names.Add(n);
        foreach (var n in machine.Keys) names.Add(n);
        foreach (var n in session.Keys) names.Add(n);

        var findings = new List<KeyFinding>();
        foreach (var name in names)
        {
            string? value;
            KeyScope scope;
            string source;

            if (user.TryGetValue(name, out value) && !string.IsNullOrWhiteSpace(value))
            {
                scope = KeyScope.User;
                source = UserSource;
            }
            else if (machine.TryGetValue(name, out value) && !string.IsNullOrWhiteSpace(value))
            {
                scope = KeyScope.Machine;
                source = MachineSource;
            }
            else if (session.TryGetValue(name, out value) && !string.IsNullOrWhiteSpace(value))
            {
                scope = KeyScope.Session;
                source = SessionSource;
            }
            else
            {
                continue;
            }

            var trimmed = value.Trim();
            var secretName = KeyClassifier.IsSecretName(name);
            var isAiName = KeyClassifier.TryGetAiProvider(name, out var aiProvider);
            if (!isAiName && KeyClassifier.IsIgnoredName(name)) continue;
            var shape = SmartSecretDetector.DetectByValue(trimmed);

            // Smart capture: secret-ish name, known AI key name, strong value shape, or
            // connection-string style name carrying credentials.
            var connectionName = KeyClassifier.IsConnectionName(name) && shape.Matched && shape.Category == KeyCategory.Database;
            if (!secretName && !isAiName && !shape.Matched) continue;

            KeyCategory category;
            if (isAiName) category = KeyCategory.Ai;
            else if (shape.Strong) category = shape.Category;
            else if (connectionName) category = KeyCategory.Database;
            else category = KeyClassifier.Categorize(name);

            string? provider = null;
            if (isAiName) provider = aiProvider;
            else if (shape.Matched && shape.Strong) provider = shape.Label;
            else if (shape.Matched && !shape.Strong) provider = shape.Label;

            findings.Add(new KeyFinding(
                Name: name,
                Category: category,
                Scope: scope,
                Source: source,
                ValueLength: trimmed.Length,
                Fingerprint: Fingerprint(trimmed),
                Provider: provider));
        }

        return findings
            .OrderByDescending(f => f.Category == KeyCategory.Ai)
            .ThenBy(f => f.Category)
            .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Short, non-reversible identifier for a value (first 8 hex chars of SHA-256).</summary>
    public static string Fingerprint(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash, 0, 4).ToLowerInvariant();
    }
}
