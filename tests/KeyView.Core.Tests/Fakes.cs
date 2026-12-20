using KeyView.Core.Scanning;

namespace KeyView.Core.Tests;

/// <summary>Credential-shaped test fixtures built at runtime so no literal secret pattern lives in source.</summary>
internal static class Fixtures
{
    public static string Tok(params string[] parts) => string.Concat(parts);
    public const string Body = "0123456789abcdefghijklmnopqrstuvwxyz";
}

/// <summary>In-memory machine stand-in for deterministic, offline tests.</summary>
internal sealed class FakeScanEnvironment : IScanEnvironment
{
    public Dictionary<string, string> Folders { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<KeyScopeRef, Dictionary<string, string>> Env { get; } = new()
    {
        [KeyScopeRef.Session] = new(StringComparer.OrdinalIgnoreCase),
        [KeyScopeRef.User] = new(StringComparer.OrdinalIgnoreCase),
        [KeyScopeRef.Machine] = new(StringComparer.OrdinalIgnoreCase),
    };
    public Dictionary<string, string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, byte[]> Binaries { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Dirs { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Executables { get; } = new(StringComparer.OrdinalIgnoreCase);
    public DateTimeOffset FixedWriteTime { get; set; } = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    public string GetFolderPath(Environment.SpecialFolder folder) =>
        Folders.TryGetValue(folder.ToString(), out var p) ? p : $@"C:\Fake\{folder}";

    public IReadOnlyDictionary<string, string> GetEnvironmentVariables(KeyScopeRef scope) => Env[scope];

    public string? FindExecutable(string commandName) =>
        Executables.TryGetValue(commandName, out var path) ? path : null;

    public bool FileExists(string path) => Files.ContainsKey(path) || Binaries.ContainsKey(path);

    public bool DirectoryExists(string path) =>
        Dirs.Contains(path) || Files.Keys.Any(f => IsUnder(f, path)) || Binaries.Keys.Any(f => IsUnder(f, path));

    public long FileLength(string path)
    {
        if (Files.TryGetValue(path, out var text)) return System.Text.Encoding.UTF8.GetByteCount(text);
        if (Binaries.TryGetValue(path, out var bytes)) return bytes.Length;
        return 0;
    }

    public string? ReadAllText(string path) => Files.TryGetValue(path, out var text) ? text : null;

    public byte[]? ReadAllBytes(string path)
    {
        if (Binaries.TryGetValue(path, out var bytes)) return bytes;
        if (Files.TryGetValue(path, out var text)) return System.Text.Encoding.UTF8.GetBytes(text);
        return null;
    }

    public DateTimeOffset GetLastWriteTime(string path) => FixedWriteTime;

    public IReadOnlyList<string> ListFiles(string directory) =>
        Files.Keys.Concat(Binaries.Keys)
            .Where(f => string.Equals(Path.GetDirectoryName(f), directory.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public IReadOnlyList<string> ListDirectories(string directory)
    {
        var parent = directory.TrimEnd('\\', '/');
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in Dirs)
            if (string.Equals(Path.GetDirectoryName(d.TrimEnd('\\', '/')), parent, StringComparison.OrdinalIgnoreCase)) result.Add(d);
        foreach (var file in Files.Keys.Concat(Binaries.Keys))
        {
            var current = Path.GetDirectoryName(file);
            while (!string.IsNullOrEmpty(current))
            {
                var up = Path.GetDirectoryName(current);
                if (string.Equals(up, parent, StringComparison.OrdinalIgnoreCase)) { result.Add(current); break; }
                if (string.IsNullOrEmpty(up) || up.Length >= current.Length) break;
                current = up;
            }
        }
        return result.ToList();
    }

    private static bool IsUnder(string file, string dir) =>
        file.StartsWith(dir.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
