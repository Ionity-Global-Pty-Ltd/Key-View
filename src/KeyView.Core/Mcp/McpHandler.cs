using System.Text.Json;
using System.Text.Json.Nodes;
using KeyView.Core.Scanning;

namespace KeyView.Mcp;

/// <summary>
/// Minimal, dependency-free MCP (Model Context Protocol) server core over stdio JSON-RPC.
/// Lets AI agents (Claude, OpenCode, Ionity Fusion, AEDi …) ask Key-View for metadata-only insight:
/// scan, posture, localhost services, AI footprint, CLI connectors and the activity log.
/// No secret values are ever returned.
/// </summary>
public static class McpHandler
{
    public const string ServerName = "key-view";
    public const string ServerVersion = "1.3.0";
    public const string DefaultProtocol = "2024-11-05";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public static readonly (string Name, string Description)[] Tools =
    {
        ("keyview_scan", "Run a full local Key-View scan and return the metadata-only report (keys, SSH keys, certificates, .env files, localhost services, AI footprint, posture, CLI connectors, activity log). Secret values are never included."),
        ("keyview_posture", "Return the 0-100 security & hygiene posture score, grade, findings and recommended fixes for this machine."),
        ("keyview_localhost", "List localhost services (loopback vs exposed), network availability and local AI runtimes."),
        ("keyview_ai_footprint", "Return the Shadow-AI footprint: AI assistants/IDEs, local runtimes with models, provider keys and AI services."),
        ("keyview_cli_connectors", "List CLI connectors detected on this machine with active/signed-in state (offline evidence)."),
        ("keyview_activity_log", "Return recent activity log events with status, description and uptime."),
        ("keyview_neuromathway", "Run the Static Neuro-Symbolic Neuromathway engine (Symbolic + Vector + 1-hop GAT) to rank top credential/service/AI-footprint attention insights."),
        ("keyview_export_sft", "Export POPIA de-identified JSONL training pairs for SFT/LoRA distillation into the separate ml-raw-deidentified store (no PII, no secrets)."),
    };

    /// <summary>Handle one JSON-RPC line. Returns the JSON response line, or null for notifications.</summary>
    public static string? HandleLine(string line, Func<KeyView.Core.Models.ScanReport> scan)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        JsonDocument doc;
        try { doc = JsonDocument.Parse(line); }
        catch { return Error(null, -32700, "Parse error"); }

        using (doc)
        {
            var root = doc.RootElement;
            string? method = root.TryGetProperty("method", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
            JsonElement? id = root.TryGetProperty("id", out var idEl) && idEl.ValueKind is JsonValueKind.Number or JsonValueKind.String ? idEl : null;
            if (method is null) return id is null ? null : Error(id, -32600, "Invalid Request");
            if (method.StartsWith("notifications/", StringComparison.Ordinal)) return null;

            try
            {
                switch (method)
                {
                    case "initialize":
                        {
                            string proto = DefaultProtocol;
                            if (root.TryGetProperty("params", out var p) && p.ValueKind == JsonValueKind.Object
                                && p.TryGetProperty("protocolVersion", out var pv) && pv.ValueKind == JsonValueKind.String)
                                proto = pv.GetString() ?? DefaultProtocol;
                            var result = new JsonObject
                            {
                                ["protocolVersion"] = proto,
                                ["capabilities"] = new JsonObject { ["tools"] = new JsonObject { ["listChanged"] = false } },
                                ["serverInfo"] = new JsonObject { ["name"] = ServerName, ["version"] = ServerVersion },
                                ["instructions"] = "Key-View by Ionity Global - metadata-only credential, localhost and Shadow-AI visibility for this machine. Values are never exposed. Call keyview_scan for the full report, keyview_posture for the security score and fixes.",
                            };
                            return Result(id, result);
                        }
                    case "ping":
                        return Result(id, new JsonObject());
                    case "tools/list":
                        {
                            var arr = new JsonArray();
                            foreach (var (name, desc) in Tools)
                            {
                                arr.Add(new JsonObject
                                {
                                    ["name"] = name,
                                    ["description"] = desc,
                                    ["inputSchema"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject(), ["additionalProperties"] = false },
                                });
                            }
                            return Result(id, new JsonObject { ["tools"] = arr });
                        }
                    case "tools/call":
                        {
                            string? tool = null;
                            if (root.TryGetProperty("params", out var p) && p.ValueKind == JsonValueKind.Object && p.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                                tool = n.GetString();
                            if (tool is null) return Error(id, -32602, "Missing tool name");
                            if (!Tools.Any(t => t.Name == tool)) return ToolResult(id, $"Unknown tool: {tool}", isError: true);
                            var report = scan();
                            string payload = tool switch
                            {
                                "keyview_scan" => JsonSerializer.Serialize(report, JsonOpts),
                                "keyview_posture" => JsonSerializer.Serialize(report.Posture, JsonOpts),
                                "keyview_localhost" => JsonSerializer.Serialize(new { report.NetworkAvailable, services = report.Services, aiRuntimes = report.AiTools.Where(t => t.Category is "Local runtime" or "AI service") }, JsonOpts),
                                "keyview_ai_footprint" => JsonSerializer.Serialize(new { count = report.AiToolCount, tools = report.AiTools }, JsonOpts),
                                "keyview_cli_connectors" => JsonSerializer.Serialize(new { active = report.ActiveConnectorCount, installed = report.InstalledConnectorCount, connectors = report.Connectors }, JsonOpts),
                                "keyview_activity_log" => JsonSerializer.Serialize(new { events = report.ActivityLog }, JsonOpts),
                                "keyview_neuromathway" => JsonSerializer.Serialize(KeyView.Core.Intelligence.NeuromathwayEngine.Analyze(report), JsonOpts),
                                "keyview_export_sft" => SerializeSftExport(report),
                                _ => "{}",
                            };
                            return ToolResult(id, payload, isError: false);
                        }
                    default:
                        return Error(id, -32601, $"Method not found: {method}");
                }
            }
            catch (Exception ex)
            {
                return Error(id, -32603, "Internal error: " + ex.Message);
            }
        }
    }

    private static string SerializeSftExport(KeyView.Core.Models.ScanReport report)
    {
        var (filePath, count) = KeyView.Core.Intelligence.NeuromathwayEngine.ExportDeidentifiedSftDataset(report);
        return JsonSerializer.Serialize(new { exported = true, filePath, recordCount = count, governance = KeyView.Core.Intelligence.PopiaDeidentifier.GovernanceNote }, JsonOpts);
    }

    private static string Result(JsonElement? id, JsonNode result)
    {
        var resp = new JsonObject { ["jsonrpc"] = "2.0", ["result"] = result };
        if (id is { } i) resp["id"] = JsonNode.Parse(i.GetRawText());
        return resp.ToJsonString();
    }

    private static string ToolResult(JsonElement? id, string text, bool isError)
    {
        var result = new JsonObject
        {
            ["content"] = new JsonArray { new JsonObject { ["type"] = "text", ["text"] = text } },
            ["isError"] = isError,
        };
        return Result(id, result);
    }

    private static string Error(JsonElement? id, int code, string message)
    {
        var resp = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
        };
        if (id is { } i) resp["id"] = JsonNode.Parse(i.GetRawText());
        else resp["id"] = null;
        return resp.ToJsonString();
    }
}
