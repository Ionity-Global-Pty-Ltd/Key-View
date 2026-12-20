using System.Security.Cryptography;
using System.Text;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Finds SSH keys in ~/.ssh. Reads only what is needed to describe the key (type, encryption state,
/// public-key fingerprint, comment). Private key material is never stored on a finding or displayed.
/// </summary>
public sealed class SshKeyScanner
{
    private static readonly HashSet<string> SkipNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "known_hosts", "known_hosts.old", "config", "authorized_keys", "authorized_keys2", "environment", "rc",
    };

    private readonly IScanEnvironment _env;

    public SshKeyScanner(IScanEnvironment env) => _env = env;

    public IReadOnlyList<SshKeyFinding> Scan()
    {
        var home = _env.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(home)) return Array.Empty<SshKeyFinding>();
        var sshDir = Path.Combine(home, ".ssh");
        if (!_env.DirectoryExists(sshDir)) return Array.Empty<SshKeyFinding>();

        var results = new List<SshKeyFinding>();
        var handledPublic = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in _env.ListFiles(sshDir))
        {
            var name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(name) || SkipNames.Contains(name) || name.EndsWith(".pub", StringComparison.OrdinalIgnoreCase))
                continue;

            var text = _env.ReadAllText(path);
            var looksPrivate = text is not null && (text.Contains("PRIVATE KEY", StringComparison.Ordinal) || text.StartsWith("PuTTY-User-Key-File-", StringComparison.Ordinal));
            var looksKeyName = name.StartsWith("id_", StringComparison.OrdinalIgnoreCase)
                               || name.EndsWith(".pem", StringComparison.OrdinalIgnoreCase)
                               || name.EndsWith(".key", StringComparison.OrdinalIgnoreCase)
                               || name.EndsWith(".ppk", StringComparison.OrdinalIgnoreCase);
            if (!looksPrivate && !looksKeyName) continue;

            var pubPath = path + ".pub";
            SshPublic? pub = null;
            if (_env.FileExists(pubPath))
            {
                pub = ParsePublic(_env.ReadAllText(pubPath));
                handledPublic.Add(pubPath);
            }

            var encrypted = text is not null && IsEncrypted(text);
            var algorithm = pub?.Algorithm ?? AlgorithmFromNameOrContent(name, text);

            // Never touch or fingerprint private key material — only the public half has a fingerprint.
            var finding = new SshKeyFinding(
                Name: name,
                Algorithm: algorithm,
                HasPrivateKey: true,
                HasPublicKey: pub is not null,
                Comment: pub?.Comment,
                Fingerprint: pub?.Fingerprint ?? string.Empty,
                Path: path,
                Modified: _env.GetLastWriteTime(path),
                Encrypted: encrypted,
                Detail: $"{algorithm} private key ({(encrypted ? "encrypted" : "unencrypted")})" +
                        (pub is not null ? " · public key present" : " · no .pub file"));
            results.Add(finding);
        }

        // Standalone public keys (no matching private key file)
        foreach (var path in _env.ListFiles(sshDir))
        {
            var name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(name) || !name.EndsWith(".pub", StringComparison.OrdinalIgnoreCase) || handledPublic.Contains(path))
                continue;
            var pub = ParsePublic(_env.ReadAllText(path));
            if (pub is null) continue;
            results.Add(new SshKeyFinding(
                Name: name,
                Algorithm: pub.Algorithm,
                HasPrivateKey: false,
                HasPublicKey: true,
                Comment: pub.Comment,
                Fingerprint: pub.Fingerprint,
                Path: path,
                Modified: _env.GetLastWriteTime(path),
                Encrypted: false,
                Detail: $"{pub.Algorithm} public key only (no matching private key)"));
        }

        return results
            .OrderByDescending(r => r.HasPrivateKey)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private sealed record SshPublic(string Algorithm, string Fingerprint, string? Comment);

    private static SshPublic? ParsePublic(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var line = text.Trim().Split('\n')[0].Trim();
        var parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;
        var type = parts[0];
        var blobText = parts[1];
        var comment = parts.Length > 2 ? parts[2].Trim() : null;
        if (comment is { Length: 0 }) comment = null;

        string fingerprint;
        try
        {
            var blob = Convert.FromBase64String(blobText);
            var hash = SHA256.HashData(blob);
            fingerprint = "SHA256:" + Convert.ToBase64String(hash).TrimEnd('=');
        }
        catch
        {
            var raw = SHA256.HashData(Encoding.UTF8.GetBytes(line));
            fingerprint = "SHA256:" + Convert.ToBase64String(raw).TrimEnd('=');
        }
        return new SshPublic(MapAlgorithm(type), fingerprint, comment);
    }

    private static string MapAlgorithm(string type) => type switch
    {
        "ssh-ed25519" => "Ed25519",
        "ssh-rsa" => "RSA",
        "ssh-dss" => "DSA",
        "ecdsa-sha2-nistp256" => "ECDSA P-256",
        "ecdsa-sha2-nistp384" => "ECDSA P-384",
        "ecdsa-sha2-nistp521" => "ECDSA P-521",
        "sk-ssh-ed25519@openssh.com" => "Ed25519 (FIDO)",
        "sk-ecdsa-sha2-nistp256@openssh.com" => "ECDSA (FIDO)",
        _ => type,
    };

    private static string AlgorithmFromNameOrContent(string fileName, string? content)
    {
        var lower = fileName.ToLowerInvariant();
        if (lower.Contains("ed25519")) return "Ed25519";
        if (lower.Contains("ecdsa")) return "ECDSA";
        if (lower.Contains("rsa")) return "RSA";
        if (lower.Contains("dsa")) return "DSA";
        if (content is not null)
        {
            if (content.Contains("OPENSSH PRIVATE KEY", StringComparison.Ordinal)) return "OpenSSH";
            if (content.Contains("RSA PRIVATE KEY", StringComparison.Ordinal)) return "RSA";
            if (content.Contains("EC PRIVATE KEY", StringComparison.Ordinal)) return "ECDSA";
            if (content.Contains("DSA PRIVATE KEY", StringComparison.Ordinal)) return "DSA";
            if (content.StartsWith("PuTTY-User-Key-File-", StringComparison.Ordinal)) return "PuTTY";
        }
        return "SSH";
    }

    private static bool IsEncrypted(string text)
    {
        if (text.Contains("BEGIN ENCRYPTED PRIVATE KEY", StringComparison.Ordinal)) return true;
        if (text.Contains("ENCRYPTED", StringComparison.Ordinal) && !text.Contains("OPENSSH PRIVATE KEY", StringComparison.Ordinal)) return true;
        if (text.StartsWith("PuTTY-User-Key-File-", StringComparison.Ordinal))
            return !text.Contains("Encryption: none", StringComparison.OrdinalIgnoreCase) && text.Contains("Encryption:", StringComparison.OrdinalIgnoreCase);

        if (text.Contains("BEGIN OPENSSH PRIVATE KEY", StringComparison.Ordinal))
        {
            var cipher = TryReadOpenSshCipher(text);
            if (cipher is null) return false;
            return !string.Equals(cipher, "none", StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    /// <summary>Reads the OpenSSH private-key container header (magic + cipher name) — no key bytes kept.</summary>
    private static string? TryReadOpenSshCipher(string text)
    {
        try
        {
            const string begin = "-----BEGIN OPENSSH PRIVATE KEY-----";
            const string end = "-----END OPENSSH PRIVATE KEY-----";
            int i = text.IndexOf(begin, StringComparison.Ordinal);
            int j = text.IndexOf(end, StringComparison.Ordinal);
            if (i < 0 || j < 0 || j <= i) return null;
            var body = text[(i + begin.Length)..j];
            var chars = new StringBuilder();
            foreach (var ch in body)
                if (!char.IsWhiteSpace(ch)) chars.Append(ch);
            var bytes = Convert.FromBase64String(chars.ToString());
            const string magic = "openssh-key-v1\0";
            if (bytes.Length < magic.Length + 4) return null;
            var pos = magic.Length;
            int len = (bytes[pos] << 24) | (bytes[pos + 1] << 16) | (bytes[pos + 2] << 8) | bytes[pos + 3];
            pos += 4;
            if (len <= 0 || len > 64 || pos + len > bytes.Length) return null;
            return Encoding.ASCII.GetString(bytes, pos, len);
        }
        catch
        {
            return null;
        }
    }
}
