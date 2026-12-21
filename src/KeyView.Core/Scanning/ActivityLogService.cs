using System.Text.Json;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Persistent activity log: tracks every item Key-View senses (keys, SSH keys, certificates, env files,
/// CLI connectors, localhost services, network state) with first-seen time (uptime), status and a
/// human-readable connection description. Emits events only when an item is detected, changes or goes away.
/// Stored locally in %LOCALAPPDATA%\KeyView (activity-state.json + activity-log.jsonl).
/// </summary>
public sealed class ActivityLogService
{
    private const int MaxEventsReturned = 14;
    private const int MaxEventsKept = 300;

    private readonly string _dir;
    private readonly string _ledgerPath;
    private readonly string _eventsPath;
    private readonly object _gate = new();

    public ActivityLogService(string? directory = null)
    {
        var baseDir = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeyView");
        _dir = baseDir;
        _ledgerPath = Path.Combine(baseDir, "activity-state.json");
        _eventsPath = Path.Combine(baseDir, "activity-log.jsonl");
    }

    private sealed class Entry
    {
        public string Id { get; set; } = "";
        public string Kind { get; set; } = "";
        public string Name { get; set; } = "";
        public string Status { get; set; } = "";
        public string Description { get; set; } = "";
        public DateTimeOffset FirstSeen { get; set; }
        public DateTimeOffset LastSeen { get; set; }
        public bool Active { get; set; }
    }

    private sealed record Snap(string Id, string Kind, string Name, string Status, string Description, bool Active);

    private static string KindOf(KeyCategory c) => c switch
    {
        KeyCategory.Ai => "AI",
        KeyCategory.Cloud => "CLOUD",
        KeyCategory.DevOps => "DEV",
        KeyCategory.Payments => "PAY",
        KeyCategory.Messaging => "MSG",
        KeyCategory.Database => "DB",
        _ => "ENV",
    };

    public IReadOnlyList<ActivityEvent> Apply(ScanReport report, DateTimeOffset now)
    {
        lock (_gate)
        {
            try
            {
                var snaps = BuildSnapshots(report);
                var ledger = LoadLedger();
                var newEvents = new List<ActivityEvent>();

                foreach (var s in snaps.Values)
                {
                    if (!ledger.TryGetValue(s.Id, out var e))
                    {
                        e = new Entry { Id = s.Id, FirstSeen = now };
                        ledger[s.Id] = e;
                        var action = s.Kind switch
                        {
                            "CLI" => "CONNECTED",
                            "LOCAL" => "OPENED",
                            "NET" => s.Active ? "ONLINE" : "OFFLINE",
                            _ => "DETECTED",
                        };
                        if (s.Kind != "NET" || !s.Active || e.FirstSeen == now)
                            newEvents.Add(MakeEvent(now, s.Kind, action, s.Name, s.Status, s.Description, 0, s.Active));
                    }
                    else
                    {
                        bool changed = e.Active != s.Active || !string.Equals(e.Status, s.Status, StringComparison.OrdinalIgnoreCase)
                                       || !string.Equals(e.Name, s.Name, StringComparison.Ordinal) || !string.Equals(e.Description, s.Description, StringComparison.Ordinal);
                        if (changed)
                        {
                            var action = s.Kind == "CLI" ? (s.Active ? "RECONNECTED" : "DISCONNECTED")
                                : s.Kind == "NET" ? (s.Active ? "ONLINE" : "OFFLINE")
                                : s.Kind == "LOCAL" ? "CHANGED"
                                : "CHANGED";
                            long uptime = (long)Math.Max(0, (now - e.FirstSeen).TotalSeconds);
                            newEvents.Add(MakeEvent(now, s.Kind, action, s.Name, s.Status, s.Description, uptime, s.Active));
                        }
                    }
                    e.Kind = s.Kind;
                    e.Name = s.Name;
                    e.Status = s.Status;
                    e.Description = s.Description;
                    e.LastSeen = now;
                    e.Active = s.Active;
                }

                foreach (var kv in ledger)
                {
                    if (snaps.ContainsKey(kv.Key)) continue;
                    var e = kv.Value;
                    if (!e.Active) continue;
                    long uptime = (long)Math.Max(0, (now - e.FirstSeen).TotalSeconds);
                    string action = e.Kind switch { "CLI" => "DISCONNECTED", "LOCAL" => "CLOSED", "NET" => "OFFLINE", _ => "REMOVED" };
                    newEvents.Add(MakeEvent(now, e.Kind, action, e.Name, "gone", e.Description, uptime, false));
                    e.Active = false;
                    e.LastSeen = now;
                }

                // prune stale inactive entries after a week
                foreach (var id in ledger.Where(kv => !kv.Value.Active && now - kv.Value.LastSeen > TimeSpan.FromDays(7)).Select(kv => kv.Key).ToList())
                    ledger.Remove(id);

                SaveLedger(ledger);
                return AppendAndReadEvents(newEvents);
            }
            catch
            {
                // logging must never break a scan
                return Array.Empty<ActivityEvent>();
            }
        }
    }

    /// <summary>Current item statuses with uptime (for callers that want the live table rather than events).</summary>
    public IReadOnlyDictionary<string, (string Name, string Status, string Description, long UptimeSeconds, bool Active)> Snapshot()
    {
        lock (_gate)
        {
            var now = DateTimeOffset.Now;
            var result = new Dictionary<string, (string, string, string, long, bool)>();
            foreach (var kv in LoadLedger())
            {
                var e = kv.Value;
                long up = (long)Math.Max(0, (now - e.FirstSeen).TotalSeconds);
                result[kv.Key] = (e.Name, e.Status, e.Description, up, e.Active);
            }
            return result;
        }
    }

    private static Dictionary<string, Snap> BuildSnapshots(ScanReport r)
    {
        var map = new Dictionary<string, Snap>(StringComparer.OrdinalIgnoreCase);
        foreach (var k in r.Keys)
        {
            var provider = string.IsNullOrEmpty(k.Provider) ? "" : $" · {k.Provider}";
            map[$"env:{k.Name}"] = new Snap($"env:{k.Name}", KindOf(k.Category), k.Name, k.Category.ToString(),
                $"{k.Category.ToString().ToLowerInvariant()} key · {k.Scope} scope{k.Provider switch { null => "", _ => $" · {k.Provider}" }} · fingerprint {k.Fingerprint}", true);
        }
        foreach (var s in r.SshKeys)
        {
            string status = s.HasPrivateKey ? (s.Encrypted ? "private · encrypted" : "private · unencrypted") : "public only";
            string desc = $"{s.Algorithm} · {(string.IsNullOrEmpty(s.Fingerprint) ? "no public fingerprint" : s.Fingerprint)}{(s.Comment is null ? "" : " · " + s.Comment)} · {s.Path}";
            map[$"ssh:{s.Path}"] = new Snap($"ssh:{s.Path}", "SSH", s.Name, status, desc, true);
        }
        foreach (var c in r.Certificates)
        {
            string status = c.Format == "PKCS#12" ? "container" : (c.IsExpired ? "expired" : $"valid · {c.DaysRemaining}d left");
            string desc = $"{c.Name} · {c.Source} · {(c.NotAfter is null ? "not unlocked" : $"expires {c.NotAfter:yyyy-MM-dd}")} · {c.Location}";
            map[$"cert:{(string.IsNullOrEmpty(c.Thumbprint) ? c.Location : c.Thumbprint)}"] = new Snap($"cert:{(string.IsNullOrEmpty(c.Thumbprint) ? c.Location : c.Thumbprint)}", "CERT", c.Name, status, desc, true);
        }
        foreach (var e in r.EnvironmentFiles)
        {
            map[$"envfile:{e.Path}"] = new Snap($"envfile:{e.Path}", "ENV FILE", e.Name, $"{e.VariableCount} vars",
                $"{e.Path} · names: {string.Join(", ", e.VariableNames.Take(8))}{(e.VariableCount > 8 ? ", …" : "")}", true);
        }
        foreach (var c in r.Connectors)
        {
            if (!c.Active) continue; // inactive installs are only logged when they were active before
            string desc = $"{c.Status}{(string.IsNullOrEmpty(c.ConfigPath) ? "" : " · " + c.ConfigPath)}";
            map[$"cli:{c.Id}"] = new Snap($"cli:{c.Id}", "CLI", c.Name, "connected", desc, true);
        }
        foreach (var s in r.Services)
        {
            string status = s.IsLoopbackOnly ? "localhost" : "exposed";
            string desc = $"{s.Service} · {s.Addresses} · {s.Description}";
            map[$"svc:{s.Port}"] = new Snap($"svc:{s.Port}", "LOCAL", $"localhost:{s.Port}", status, desc, true);
        }
        map["net:access"] = new Snap("net:access", "NET", "Network access", r.NetworkAvailable ? "online" : "offline",
            r.NetworkAvailable ? "Network interface available — localhost services work with or without it" : "No network access — localhost services still work offline",
            r.NetworkAvailable);
        return map;
    }

    private static ActivityEvent MakeEvent(DateTimeOffset now, string kind, string action, string name, string status, string description, long uptime, bool active) =>
        new(now, kind, action, name, status, description, uptime, active);

    private Dictionary<string, Entry> LoadLedger()
    {
        try
        {
            if (!File.Exists(_ledgerPath)) return new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            var dict = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(_ledgerPath));
            return dict is null ? new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase) : new Dictionary<string, Entry>(dict, StringComparer.OrdinalIgnoreCase);
        }
        catch { return new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase); }
    }

    private void SaveLedger(Dictionary<string, Entry> ledger)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(_ledgerPath, JsonSerializer.Serialize(ledger, new JsonSerializerOptions { WriteIndented = false }));
    }

    private IReadOnlyList<ActivityEvent> AppendAndReadEvents(List<ActivityEvent> newEvents)
    {
        var all = new List<ActivityEvent>();
        try
        {
            Directory.CreateDirectory(_dir);
            if (File.Exists(_eventsPath))
            {
                foreach (var line in File.ReadLines(_eventsPath))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    try
                    {
                        var ev = JsonSerializer.Deserialize<ActivityEvent>(line);
                        if (ev is not null) all.Add(ev);
                    }
                    catch { /* skip bad line */ }
                }
            }
            if (newEvents.Count > 0)
            {
                var opts = new JsonSerializerOptions { WriteIndented = false };
                var lines = newEvents.Select(e => JsonSerializer.Serialize(e, opts));
                File.AppendAllLines(_eventsPath, lines);
                all.AddRange(newEvents);
            }
            // Keep the file bounded (rewrite when it grows too large)
            if (all.Count > MaxEventsKept + 60)
            {
                var kept = all.Skip(all.Count - MaxEventsKept).ToList();
                var opts = new JsonSerializerOptions { WriteIndented = false };
                File.WriteAllLines(_eventsPath, kept.Select(e => JsonSerializer.Serialize(e, opts)));
                all = kept;
            }
        }
        catch { /* ignore persistence errors */ }

        return all.OrderByDescending(e => e.Timestamp).Take(MaxEventsReturned).ToList();
    }
}
