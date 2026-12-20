using System.Runtime.InteropServices;

namespace KeyView.Core.Scanning;

/// <summary>
/// Abstraction over the local machine so scanners can be unit-tested without touching the real OS.
/// </summary>
public interface IScanEnvironment
{
    /// <summary>Folder paths (UserProfile, ApplicationData, LocalApplicationData).</summary>
    string GetFolderPath(Environment.SpecialFolder folder);

    /// <summary>Environment variables of a given scope. Process scope is the current session.</summary>
    IReadOnlyDictionary<string, string> GetEnvironmentVariables(KeyScopeRef scope);

    /// <summary>Resolve an executable on PATH (with PATHEXT on Windows). Returns full path or null.</summary>
    string? FindExecutable(string commandName);

    bool FileExists(string path);
    bool DirectoryExists(string path);
    long FileLength(string path);
    string? ReadAllText(string path);
    byte[]? ReadAllBytes(string path);
    DateTimeOffset GetLastWriteTime(string path);
    IReadOnlyList<string> ListFiles(string directory);
    IReadOnlyList<string> ListDirectories(string directory);
}

/// <summary>Lightweight scope selector for <see cref="IScanEnvironment.GetEnvironmentVariables"/>.</summary>
public enum KeyScopeRef
{
    Session,
    User,
    Machine,
}

/// <summary>Real Windows implementation backed by the registry environment and the file system.</summary>
public sealed class WindowsScanEnvironment : IScanEnvironment
{
    private readonly Lazy<string[]> _pathDirectories;
    private readonly Lazy<string[]> _pathExtensions;

    public WindowsScanEnvironment()
    {
        _pathDirectories = new Lazy<string[]>(() =>
            (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(SafeTrimQuotes)
                .Where(d => d.Length > 0)
                .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
                .ToArray());

        _pathExtensions = new Lazy<string[]>(() =>
        {
            if (!OperatingSystem.IsWindows())
            {
                // On Linux/macOS executables usually have no extension; keep the empty extension first.
                return new[] { string.Empty, ".sh" };
            }
            var raw = Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD";
            var list = raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(e => e.StartsWith('.') ? e : "." + e)
                .ToList();
            // Include PowerShell/cmd script shims used by npm-installed CLIs.
            foreach (var extra in new[] { ".ps1", ".cmd", ".bat" })
                if (!list.Contains(extra, StringComparer.OrdinalIgnoreCase)) list.Add(extra);
            return list.ToArray();
        });
    }

    public string GetFolderPath(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);

    public IReadOnlyDictionary<string, string> GetEnvironmentVariables(KeyScopeRef scope)
    {
        var target = scope switch
        {
            KeyScopeRef.User => EnvironmentVariableTarget.User,
            KeyScopeRef.Machine => EnvironmentVariableTarget.Machine,
            _ => EnvironmentVariableTarget.Process,
        };
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables(target))
            {
                if (entry.Key is string k && entry.Value is string v) dict[k] = v;
            }
        }
        catch
        {
            // Non-fatal: an unreadable scope simply reports no variables.
        }
        return dict;
    }

    public string? FindExecutable(string commandName)
    {
        if (string.IsNullOrWhiteSpace(commandName)) return null;
        if (Path.IsPathRooted(commandName) && File.Exists(commandName)) return commandName;

        var extensions = _pathExtensions.Value;
        foreach (var dir in _pathDirectories.Value)
        {
            foreach (var ext in extensions)
            {
                string candidate;
                try { candidate = Path.Combine(dir, commandName + ext); }
                catch { continue; }
                if (File.Exists(candidate)) return candidate;
            }
        }
        return null;
    }

    public bool FileExists(string path)
    {
        try { return path.Length > 0 && File.Exists(path); } catch { return false; }
    }

    public bool DirectoryExists(string path)
    {
        try { return path.Length > 0 && Directory.Exists(path); } catch { return false; }
    }

    public long FileLength(string path)
    {
        try { return File.Exists(path) ? new FileInfo(path).Length : 0; } catch { return 0; }
    }

    public string? ReadAllText(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : null; } catch { return null; }
    }

    public byte[]? ReadAllBytes(string path)
    {
        try { return File.Exists(path) ? File.ReadAllBytes(path) : null; } catch { return null; }
    }

    public DateTimeOffset GetLastWriteTime(string path)
    {
        try { return File.Exists(path) ? new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero) : DateTimeOffset.MinValue; }
        catch { return DateTimeOffset.MinValue; }
    }

    public IReadOnlyList<string> ListFiles(string directory)
    {
        try { return Directory.Exists(directory) ? Directory.GetFiles(directory) : Array.Empty<string>(); }
        catch { return Array.Empty<string>(); }
    }

    public IReadOnlyList<string> ListDirectories(string directory)
    {
        try { return Directory.Exists(directory) ? Directory.GetDirectories(directory) : Array.Empty<string>(); }
        catch { return Array.Empty<string>(); }
    }

    private static string SafeTrimQuotes(string value) =>
        value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? value[1..^1] : value;
}
