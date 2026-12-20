using System.Security.Cryptography.X509Certificates;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Finds certificates in the current user's personal certificate store (Windows) and as local files
/// (*.crt, *.cer, *.pem, *.der, *.pfx, *.p12) in common folders. Only public certificate metadata is read;
/// PKCS#12 containers are listed without ever attempting to unlock them.
/// </summary>
public sealed class CertificateScanner
{
    private const int MaxDirs = 1600;
    private const int MaxFiles = 40;

    private static readonly HashSet<string> CertExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".crt", ".cer", ".pem", ".der", ".pfx", ".p12",
    };

    private static readonly HashSet<string> SkipDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", ".git", ".vs", "bin", "obj", ".venv", "venv", "__pycache__", "appdata",
        "$recycle.bin", "system volume information", ".next", ".nuxt", "target",
    };

    private readonly IScanEnvironment _env;
    private readonly bool _scanSystemStore;

    public CertificateScanner(IScanEnvironment env, bool scanSystemStore = true)
    {
        _env = env;
        _scanSystemStore = scanSystemStore;
    }

    public IReadOnlyList<CertificateFinding> Scan()
    {
        var list = new List<CertificateFinding>();
        var seenThumbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (_scanSystemStore && OperatingSystem.IsWindows()) ScanWindowsStore(list, seenThumbs);
        ScanFiles(list, seenThumbs);

        return list
            .OrderBy(c => c.IsExpired)
            .ThenBy(c => c.DaysRemaining ?? int.MaxValue)
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void ScanWindowsStore(List<CertificateFinding> list, HashSet<string> seenThumbs)
    {
        try
        {
            using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
            foreach (var cert in store.Certificates)
            {
                try
                {
                    var finding = FromX509(cert, "Windows certificate store", @"CurrentUser\My", "X.509",
                        "Personal certificate · " + (cert.HasPrivateKey ? "includes private key" : "public certificate only"));
                    if (seenThumbs.Add(finding.Thumbprint)) list.Add(finding);
                }
                catch { /* skip malformed entries */ }
            }
        }
        catch
        {
            // Store unavailable on this platform/session — file scan still runs.
        }
    }

    private void ScanFiles(List<CertificateFinding> list, HashSet<string> seenThumbs)
    {
        var home = _env.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var docs = _env.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var desktop = _env.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var downloads = _env.GetFolderPath(Environment.SpecialFolder.UserProfile);
        downloads = string.IsNullOrEmpty(downloads) ? string.Empty : Path.Combine(downloads, "Downloads");

        var roots = new (string Path, int Depth)[]
        {
            (home, 0),
            (Path.Combine(home, ".certs"), 2),
            (Path.Combine(home, ".certificates"), 2),
            (Path.Combine(home, ".ssl"), 2),
            (Path.Combine(home, "certs"), 2),
            (Path.Combine(home, ".pki"), 2),
            (docs, 2),
            (desktop, 2),
            (downloads, 2),
        };

        int visitedDirs = 0, processedFiles = 0;
        foreach (var (root, depth) in roots)
        {
            if (string.IsNullOrEmpty(root) || !_env.DirectoryExists(root)) continue;
            Walk(root, depth, list, seenThumbs, ref visitedDirs, ref processedFiles);
            if (processedFiles >= MaxFiles) break;
        }
    }

    private void Walk(string dir, int depth, List<CertificateFinding> list, HashSet<string> seenThumbs, ref int visitedDirs, ref int processedFiles)
    {
        if (visitedDirs >= MaxDirs || processedFiles >= MaxFiles) return;
        visitedDirs++;

        foreach (var file in _env.ListFiles(dir))
        {
            if (processedFiles >= MaxFiles) return;
            var ext = Path.GetExtension(file);
            if (!CertExtensions.Contains(ext)) continue;
            processedFiles++;
            ProcessFile(file, ext.ToLowerInvariant(), list, seenThumbs);
        }

        if (depth <= 0) return;
        foreach (var sub in _env.ListDirectories(dir))
        {
            var name = Path.GetFileName(sub);
            if (string.IsNullOrEmpty(name) || SkipDirs.Contains(name)) continue;
            Walk(sub, depth - 1, list, seenThumbs, ref visitedDirs, ref processedFiles);
            if (visitedDirs >= MaxDirs || processedFiles >= MaxFiles) return;
        }
    }

    private void ProcessFile(string path, string ext, List<CertificateFinding> list, HashSet<string> seenThumbs)
    {
        try
        {
            if (ext is ".pfx" or ".p12")
            {
                var fileName = Path.GetFileName(path);
                list.Add(new CertificateFinding(
                    Name: fileName,
                    Subject: "(PKCS#12 container)",
                    Issuer: "—",
                    Thumbprint: string.Empty,
                    NotBefore: null,
                    NotAfter: null,
                    HasPrivateKey: true,
                    Source: "Certificate file",
                    Location: path,
                    Format: "PKCS#12",
                    IsExpired: false,
                    DaysRemaining: null,
                    Detail: "PKCS#12 bundle — listed without being unlocked. Open it in your certificate manager to inspect."));
                return;
            }

            var bytes = _env.ReadAllBytes(path);
            if (bytes is null || bytes.Length == 0) return;

            X509Certificate2? cert = null;
            try
            {
                if (ext is ".pem" or ".crt" or ".cer")
                {
                    var text = _env.ReadAllText(path);
                    if (!string.IsNullOrEmpty(text) && text.Contains("-----BEGIN", StringComparison.Ordinal))
                    {
                        try { cert = X509Certificate2.CreateFromPem(text); } catch { cert = null; }
                    }
                }
                if (cert is null)
                {
                    try { cert = X509CertificateLoader.LoadCertificate(bytes); } catch { cert = null; }
                }
            }
            catch { cert = null; }

            if (cert is null) return;
            var format = ext == ".pem" ? "PEM" : "X.509";
            var finding = FromX509(cert, "Certificate file", path, format,
                "Certificate file · " + (cert.HasPrivateKey ? "includes private key" : "public certificate"));
            if (seenThumbs.Add(finding.Thumbprint)) list.Add(finding);
        }
        catch
        {
            // Unreadable/corrupt certificate files are ignored safely.
        }
    }

    private static CertificateFinding FromX509(X509Certificate2 cert, string source, string location, string format, string detailPrefix)
    {
        var now = DateTimeOffset.Now;
        DateTimeOffset notBefore, notAfter;
        try { notBefore = new DateTimeOffset(cert.NotBefore); } catch { notBefore = DateTimeOffset.MinValue; }
        try { notAfter = new DateTimeOffset(cert.NotAfter); } catch { notAfter = DateTimeOffset.MaxValue; }
        var expired = now > notAfter;
        int? days = expired ? 0 : (int)Math.Floor((notAfter - now).TotalDays);

        string name;
        try { name = cert.GetNameInfo(X509NameType.SimpleName, false); } catch { name = string.Empty; }
        if (string.IsNullOrWhiteSpace(name))
        {
            try { name = cert.GetNameInfo(X509NameType.SimpleName, true); } catch { name = string.Empty; }
        }
        if (string.IsNullOrWhiteSpace(name)) name = cert.Thumbprint.Length >= 8 ? "Cert " + cert.Thumbprint[..8] : "Certificate";

        var status = expired ? "EXPIRED" : $"{days} day{(days == 1 ? "" : "s")} left";
        return new CertificateFinding(
            Name: name.Trim(),
            Subject: cert.Subject,
            Issuer: cert.Issuer,
            Thumbprint: cert.Thumbprint ?? string.Empty,
            NotBefore: notBefore,
            NotAfter: notAfter,
            HasPrivateKey: cert.HasPrivateKey,
            Source: source,
            Location: location,
            Format: format,
            IsExpired: expired,
            DaysRemaining: days,
            Detail: $"{detailPrefix} · {status}");
    }
}
