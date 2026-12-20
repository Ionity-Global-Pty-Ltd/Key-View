using System.Text.Json;

namespace KeyView.App;

/// <summary>Small local state store for the orb position (%LOCALAPPDATA%\KeyView\state.json).</summary>
internal sealed class AppState
{
    public int? OrbX { get; set; }
    public int? OrbY { get; set; }
}

internal sealed class AppStateStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _dir;
    private readonly string _path;

    public AppStateStore()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _dir = Path.Combine(baseDir, "KeyView");
        _path = Path.Combine(_dir, "state.json");
    }

    public AppState Load()
    {
        try
        {
            if (!File.Exists(_path)) return new AppState();
            return JsonSerializer.Deserialize<AppState>(File.ReadAllText(_path)) ?? new AppState();
        }
        catch
        {
            return new AppState();
        }
    }

    public void Save(AppState state)
    {
        try
        {
            Directory.CreateDirectory(_dir);
            File.WriteAllText(_path, JsonSerializer.Serialize(state, Options));
        }
        catch
        {
            // Position persistence is best-effort only.
        }
    }
}
