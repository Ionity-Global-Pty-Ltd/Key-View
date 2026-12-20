using System.Text.RegularExpressions;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Finds environment files (.env, .env.local, production.env, …) in common project locations and records
/// only their variable NAMES and count. Values are never stored on a finding or displayed anywhere.
/// </summary>
public sealed partial class EnvironmentFileScanner
{
    private const int MaxDirs = 900;
    private const int MaxFiles = 20;
    private const int MaxStoredNames = 40;

    private static readonly HashSet<string> SkipDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", ".git", ".vs", "bin", "obj", ".venv", "venv", "__pycache__", "appdata",
        "$recycle.bin", "system volume information", ".next", ".nuxt", "target", "dist", "build", "vendor", "coverage",
    };

    private static readonly HashSet<string> TemplateNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".env.example", ".env.sample", ".env.template", ".env.dist", ".env.defaults", ".env.schema",
    };

    private readonly IScanEnvironment _env;

    public EnvironmentFileScanner(IScanEnvironment env) => _env = env;

    public IReadOnlyList<EnvironmentFileFinding> Scan()
    {
        var findings = new List<EnvironmentFileFinding>();
        var home = _env.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(home)) return findings;
        var docs = _env.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var desktop = _env.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var downloads = Path.Combine(home, "Downloads");

        var roots = new (string Path, int Depth)[]
        {
            (home, 2),
            (docs, 3),
            (desktop, 3),
            (downloads, 3),
        };

        int visitedDirs = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (root, depth) in roots)
        {
            if (string.IsNullOrEmpty(root) || !_env.DirectoryExists(root)) continue;
            Walk(root, depth, findings, seen, ref visitedDirs);
            if (findings.Count >= MaxFiles) break;
        }

        return findings
            .OrderByDescending(f => f.Modified)
            .ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
            .Take(MaxFiles)
            .ToList();
    }

    private void Walk(string dir, int depth, List<EnvironmentFileFinding> findings, HashSet<string> seen, ref int visitedDirs)
    {
        if (visitedDirs >= MaxDirs || findings.Count >= MaxFiles) return;
        visitedDirs++;

        foreach (var file in _env.ListFiles(dir))
        {
            if (findings.Count >= MaxFiles) return;
            var name = Path.GetFileName(file);
            if (!IsEnvironmentFileName(name)) continue;
            if (!seen.Add(file)) continue;
            var finding = TryRead(file, name);
            if (finding is not null) findings.Add(finding);
        }

        if (depth <= 0) return;
        foreach (var sub in _env.ListDirectories(dir))
        {
            var name = Path.GetFileName(sub);
            if (string.IsNullOrEmpty(name) || SkipDirs.Contains(name)) continue;
            Walk(sub, depth - 1, findings, seen, ref visitedDirs);
            if (visitedDirs >= MaxDirs || findings.Count >= MaxFiles) return;
        }
    }

    private EnvironmentFileFinding? TryRead(string path, string name)
    {
        var text = _env.ReadAllText(path);
        if (string.IsNullOrEmpty(text)) return null;
        if (IsTemplateFileName(name)) return null;

        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in EnvLineRegex().Matches(text))
        {
            var key = m.Groups[1].Value;
            if (seen.Add(key)) names.Add(key);
        }
        if (names.Count == 0) return null;

        var stored = names.Count > MaxStoredNames ? names.GetRange(0, MaxStoredNames) : names;
        var modified = _env.GetLastWriteTime(path);
        return new EnvironmentFileFinding(
            Name: name,
            Path: path,
            Directory: Path.GetDirectoryName(path) ?? string.Empty,
            VariableCount: names.Count,
            VariableNames: stored,
            Modified: modified,
            Detail: $"{names.Count} variable{(names.Count == 1 ? "" : "s")} · names only, values never stored");
    }

    public static bool IsEnvironmentFileName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (TemplateNames.Contains(name)) return false;
        var lower = name.ToLowerInvariant();
        if (lower == ".env") return true;
        if (lower.StartsWith(".env.", StringComparison.Ordinal)) return true;
        if (lower.EndsWith(".env", StringComparison.Ordinal) && lower.Length > 4) return true;
        return false;
    }

    private static bool IsTemplateFileName(string name)
    {
        var lower = name.ToLowerInvariant();
        return TemplateNames.Contains(lower) || lower.EndsWith(".example", StringComparison.Ordinal) || lower.EndsWith(".sample", StringComparison.Ordinal) || lower.EndsWith(".template", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"(?m)^\s*(?:export\s+)?([A-Za-z_][A-Za-z0-9_]*)\s*=")]
    private static partial Regex EnvLineRegex();
}
