using KeyView.Core.Scanning;

namespace KeyView.Core.Tests;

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
    public HashSet<string> Dirs { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Executables { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string GetFolderPath(Environment.SpecialFolder folder) =>
        Folders.TryGetValue(folder.ToString(), out var p) ? p : $@"C:\Fake\{folder}";

    public IReadOnlyDictionary<string, string> GetEnvironmentVariables(KeyScopeRef scope) => Env[scope];

    public string? FindExecutable(string commandName) =>
        Executables.TryGetValue(commandName, out var path) ? path : null;

    public bool FileExists(string path) => Files.ContainsKey(path);
    public bool DirectoryExists(string path) => Dirs.Contains(path) || Files.Keys.Any(f => f.StartsWith(path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    public long FileLength(string path) => Files.TryGetValue(path, out var text) ? System.Text.Encoding.UTF8.GetByteCount(text) : 0;
    public string? ReadAllText(string path) => Files.TryGetValue(path, out var text) ? text : null;
}
