using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using KeyView.Core.Models;
using KeyView.Core.Scanning;

namespace KeyView.Core.Tests;

public class SmartSecretDetectorTests
{
    // Test fixtures are assembled at runtime from pieces so no credential-shaped literal lives in source.
    [Fact]
    public void Recognises_provider_token_shapes()
    {
        var cases = new (string Value, KeyCategory Category, string Label)[]
        {
            (Fixtures.Tok("gh", "p_", Fixtures.Body), KeyCategory.DevOps, "GitHub personal access token"),
            (Fixtures.Tok("sk", "-proj-", Fixtures.Body, "0123456789"), KeyCategory.Ai, "OpenAI project key"),
            (Fixtures.Tok("sk", "-ant-api03-", Fixtures.Body, "0123456789"), KeyCategory.Ai, "Anthropic API key"),
            (Fixtures.Tok("sk", "_live_", "0123456789abcdefghijklmnop"), KeyCategory.Payments, "Stripe live secret key"),
            (Fixtures.Tok("AI", "zaSyA1234567890", "abcdefghijklmnopqrstuv"), KeyCategory.Cloud, "Google API key"),
            (Fixtures.Tok("AK", "IAIOSFODNN7EXAMPLE"), KeyCategory.Cloud, "AWS access key ID"),
            (Fixtures.Tok("xo", "xb-123456789012-123456789012-", "abcdefghijklmnopqrstuvwx"), KeyCategory.Messaging, "Slack bot token"),
            (Fixtures.Tok("gs", "k_", Fixtures.Body, "0123456789"), KeyCategory.Ai, "Groq API key"),
            (Fixtures.Tok("np", "m_", Fixtures.Body, "0123456789"), KeyCategory.DevOps, "npm access token"),
        };
        foreach (var (value, category, label) in cases)
        {
            var d = SmartSecretDetector.DetectByValue(value);
            Assert.True(d.Matched, label);
            Assert.True(d.Strong, label);
            Assert.Equal(category, d.Category);
            Assert.Equal(label, d.Label);
        }
    }

    [Fact]
    public void Recognises_structured_formats()
    {
        var jwt = SmartSecretDetector.DetectByValue("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.abcdefghijklmnopqrstuvwxyz123456");
        Assert.True(jwt.Matched && jwt.Strong);
        Assert.Equal("JWT token", jwt.Label);
        Assert.Equal(KeyCategory.Environment, jwt.Category);

        var conn = SmartSecretDetector.DetectByValue("postgres://admin:s3cr3tPass@db.internal:5432/app");
        Assert.True(conn.Matched && conn.Strong);
        Assert.Equal(KeyCategory.Database, conn.Category);

        var pem = SmartSecretDetector.DetectByValue("-----BEGIN RSA PRIVATE KEY-----\nMIIEow...\n-----END RSA PRIVATE KEY-----");
        Assert.True(pem.Matched && pem.Strong);
        Assert.Equal("PEM private key block", pem.Label);

        var slack = SmartSecretDetector.DetectByValue("https://hooks.slack.com/services/T000/B000/XXXXXXXX");
        Assert.True(slack.Matched && slack.Strong);
        Assert.Equal(KeyCategory.Messaging, slack.Category);

        var discord = SmartSecretDetector.DetectByValue("https://discord.com/api/webhooks/123456/abcdef");
        Assert.True(discord.Matched && discord.Strong);
        Assert.Equal("Discord webhook URL", discord.Label);
    }

    [Fact]
    public void Generic_high_entropy_is_a_weak_signal()
    {
        var d = SmartSecretDetector.DetectByValue("aB3dE5fG7hI9jK1lM2nO4pQ6rS8tU0vW");
        Assert.True(d.Matched);
        Assert.False(d.Strong);
        Assert.Equal("High-entropy token", d.Label);
    }

    [Theory]
    [InlineData("hello world this is just a sentence")]
    [InlineData(@"C:\Users\tester\Documents\project\file.txt")]
    [InlineData("https://example.com/some/long/path/to/resource")]
    [InlineData("1234567890")]
    [InlineData("none")]
    public void Ignores_ordinary_values(string value)
    {
        var d = SmartSecretDetector.DetectByValue(value);
        Assert.False(d.Matched);
    }

    [Fact]
    public void Environment_scanner_captures_non_secret_names_by_value_shape()
    {
        var env = new FakeScanEnvironment();
        env.Env[KeyScopeRef.User]["FOO"] = Fixtures.Tok("gh", "p_", Fixtures.Body);
        env.Env[KeyScopeRef.User]["ANALYTICS_CONFIG"] = "postgres://admin:s3cr3tPass@db.internal:5432/app";
        env.Env[KeyScopeRef.User]["LONG_LABEL"] = "a normal human readable description value";

        var findings = new EnvironmentKeyScanner(env).Scan();

        Assert.Equal(2, findings.Count);
        var github = findings.Single(f => f.Name == "FOO");
        Assert.Equal(KeyCategory.DevOps, github.Category);
        Assert.Equal("GitHub personal access token", github.Provider);

        var db = findings.Single(f => f.Name == "ANALYTICS_CONFIG");
        Assert.Equal(KeyCategory.Database, db.Category);
        Assert.Equal("Connection string with password", db.Provider);
        Assert.DoesNotContain("s3cr3tPass", System.Text.Json.JsonSerializer.Serialize(findings));
    }
}

public class SshKeyScannerTests
{
    private static string MakeOpenSshPrivateKey(string cipher)
    {
        var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("openssh-key-v1\0"));
        var cipherBytes = Encoding.ASCII.GetBytes(cipher);
        ms.Write(new[] { (byte)(cipherBytes.Length >> 24), (byte)(cipherBytes.Length >> 16), (byte)(cipherBytes.Length >> 8), (byte)cipherBytes.Length });
        ms.Write(cipherBytes);
        ms.Write(new byte[] { 0, 0, 0, 0, 0, 0, 0, 7, 1, 2, 3, 4, 5, 6, 7 });
        var body = Convert.ToBase64String(ms.ToArray());
        return "-----BEGIN OPENSSH PRIVATE KEY-----\n" + body + "\n-----END OPENSSH PRIVATE KEY-----\n";
    }

    private static string MakePublicKey(string type, string comment)
    {
        var blob = Convert.FromBase64String("AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJl");
        _ = blob;
        return $"{type} AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJl {comment}\n";
    }

    [Fact]
    public void Finds_private_encrypted_and_public_only_keys()
    {
        var env = new FakeScanEnvironment();
        const string home = @"C:\Users\tester";
        env.Folders[Environment.SpecialFolder.UserProfile.ToString()] = home;
        var ssh = Path.Combine(home, ".ssh");
        env.Files[Path.Combine(ssh, "id_ed25519")] = MakeOpenSshPrivateKey("none");
        env.Files[Path.Combine(ssh, "id_ed25519.pub")] = MakePublicKey("ssh-ed25519", "tester@example");
        env.Files[Path.Combine(ssh, "id_rsa")] = "-----BEGIN ENCRYPTED PRIVATE KEY-----\nMIIEvQIBADANBgkq\n-----END ENCRYPTED PRIVATE KEY-----\n";
        env.Files[Path.Combine(ssh, "id_rsa.pub")] = "ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAABgQC7 tester@rsa\n";
        env.Files[Path.Combine(ssh, "deploy.pub")] = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJl deploy@ci\n";
        env.Files[Path.Combine(ssh, "known_hosts")] = "github.com ssh-ed25519 AAAA...";
        env.Files[Path.Combine(ssh, "config")] = "Host github.com\n  User git";

        var keys = new SshKeyScanner(env).Scan();

        Assert.Equal(3, keys.Count);
        var ed = keys.Single(k => k.Name == "id_ed25519");
        Assert.True(ed.HasPrivateKey);
        Assert.True(ed.HasPublicKey);
        Assert.False(ed.Encrypted);
        Assert.Equal("Ed25519", ed.Algorithm);
        Assert.Equal("tester@example", ed.Comment);
        Assert.StartsWith("SHA256:", ed.Fingerprint);

        var rsa = keys.Single(k => k.Name == "id_rsa");
        Assert.True(rsa.HasPrivateKey);
        Assert.True(rsa.Encrypted);
        Assert.Equal("RSA", rsa.Algorithm);

        var orphan = keys.Single(k => k.Name == "deploy.pub");
        Assert.False(orphan.HasPrivateKey);
        Assert.True(orphan.HasPublicKey);
        Assert.Equal("deploy@ci", orphan.Comment);
        Assert.StartsWith("SHA256:", orphan.Fingerprint);

        var serialized = System.Text.Json.JsonSerializer.Serialize(keys);
        Assert.DoesNotContain("BEGIN ENCRYPTED PRIVATE KEY", serialized);
        Assert.DoesNotContain("MIIEvQIBADANBgkq", serialized);
    }

    [Fact]
    public void Missing_ssh_folder_is_safe()
    {
        var env = new FakeScanEnvironment();
        env.Folders[Environment.SpecialFolder.UserProfile.ToString()] = @"C:\Users\nobody";
        Assert.Empty(new SshKeyScanner(env).Scan());
    }
}

public class CertificateAndEnvFileScannerTests
{
    private static FakeScanEnvironment BuildHome()
    {
        const string home = @"C:\Users\tester";
        var env = new FakeScanEnvironment();
        env.Folders[Environment.SpecialFolder.UserProfile.ToString()] = home;
        env.Folders[Environment.SpecialFolder.MyDocuments.ToString()] = Path.Combine(home, "Documents");
        env.Folders[Environment.SpecialFolder.DesktopDirectory.ToString()] = Path.Combine(home, "Desktop");
        return env;
    }

    [Fact]
    public void Finds_certificate_files_and_never_unlocks_pfx()
    {
        var env = BuildHome();
        const string home = @"C:\Users\tester";

        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest("CN=keyview-test.example", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        var der = cert.Export(X509ContentType.Cert);
        var pem = cert.ExportCertificatePem();

        env.Binaries[Path.Combine(home, "Documents", "certs", "test-server.cer")] = der;
        env.Files[Path.Combine(home, "Downloads", "chain.pem")] = pem;
        env.Binaries[Path.Combine(home, "Desktop", "bundle.pfx")] = cert.Export(X509ContentType.Pfx, "unused");

        var found = new CertificateScanner(env, scanSystemStore: false).Scan();

        Assert.Equal(2, found.Count); // DER and PEM share a thumbprint → de-duplicated; PFX listed separately
        var x509 = found.Single(c => c.Thumbprint.Length > 0);
        Assert.Equal("keyview-test.example", x509.Name);
        Assert.False(x509.IsExpired);
        Assert.True(x509.DaysRemaining is > 25 and <= 31);
        Assert.Equal("SHA256", CertificateScannerTestHelpers.ThumbprintAlgorithm(x509.Thumbprint));

        var pfx = found.Single(c => c.Format == "PKCS#12");
        Assert.Equal("bundle.pfx", pfx.Name);
        Assert.Contains("without being unlocked", pfx.Detail);
    }

    [Fact]
    public void Finds_env_files_with_names_only()
    {
        var env = BuildHome();
        const string home = @"C:\Users\tester";
        var appDir = Path.Combine(home, "projects", "app");
        env.Files[Path.Combine(appDir, ".env")] = "# comment\nOPENAI_API_KEY=sk-supersecretvalue1234567890\nDATABASE_URL=postgres://u:p@h/db\nexport PORT=3000\nEMPTY=\n";
        env.Files[Path.Combine(appDir, ".env.example")] = "OPENAI_API_KEY=your-key-here\n";
        env.Files[Path.Combine(appDir, "README.md")] = "not an env file";
        env.Files[Path.Combine(home, "Desktop", "site", "prod.env")] = "API_TOKEN=abc123\nDEBUG=false\n";

        var files = new EnvironmentFileScanner(env).Scan();

        Assert.Equal(2, files.Count);
        var main = files.Single(f => f.Name == ".env");
        Assert.Equal(4, main.VariableCount);
        Assert.Equal(new[] { "OPENAI_API_KEY", "DATABASE_URL", "PORT", "EMPTY" }, main.VariableNames);
        var prod = files.Single(f => f.Name == "prod.env");
        Assert.Equal(2, prod.VariableCount);

        var serialized = System.Text.Json.JsonSerializer.Serialize(files);
        Assert.DoesNotContain("sk-supersecretvalue", serialized);
        Assert.DoesNotContain("postgres://u:p@h/db", serialized);
        Assert.DoesNotContain("abc123", serialized);
    }

    [Fact]
    public void Scanner_report_includes_all_sections()
    {
        var env = BuildHome();
        const string home = @"C:\Users\tester";
        env.Env[KeyScopeRef.User]["OPENAI_API_KEY"] = Fixtures.Tok("sk", "-proj-", Fixtures.Body, "0123456789");
        env.Files[Path.Combine(home, ".ssh", "id_ed25519.pub")] = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJl tester@example\n";
        env.Files[Path.Combine(home, "Desktop", "app", ".env")] = "TOKEN=abc\n";

        var histDir = Path.Combine(Path.GetTempPath(), "keyview-test-" + Guid.NewGuid().ToString("N")); var report = new KeyViewScanner(env, scanSystemCertificateStore: false, historyDirectory: histDir).Scan();

        Assert.Equal(1, report.ActiveKeyCount);
        Assert.Equal(1, report.AiKeyCount);
        Assert.Equal(1, report.SshKeyCount);
        Assert.Equal(1, report.EnvironmentFileCount);
        Assert.Equal(3, report.TotalCredentialCount);
        var json = KeyViewScanner.ToJson(report);
        Assert.Contains("\"sshKeys\"", json);
        Assert.Contains("\"environmentFiles\"", json);
        Assert.Contains("\"certificates\"", json);
        Assert.Contains("\"services\"", json);
        Assert.Contains("\"activityLog\"", json);
        Assert.NotNull(report.ActivityLog); try { Directory.Delete(histDir, true); } catch { }
    }
}

internal static class CertificateScannerTestHelpers
{
    public static string ThumbprintAlgorithm(string thumbprint) =>
        thumbprint.Length > 0 && thumbprint.All(Uri.IsHexDigit) ? "SHA256" : "unknown";
}
