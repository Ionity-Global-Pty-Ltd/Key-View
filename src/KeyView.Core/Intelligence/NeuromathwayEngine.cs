using System.Text.Json;
using KeyView.Core.Models;

namespace KeyView.Core.Intelligence;

/// <summary>One node in the static Neuro-Symbolic (Neuromathway) entity graph.</summary>
public sealed record GraphNode(string Id, string Kind, string Label, double BaseWeight, IReadOnlyList<string> Tags);

/// <summary>Directed relation between two graph nodes with a learned/symbolic attention weight.</summary>
public sealed record GraphEdge(string From, string To, string Relation, double Weight);

/// <summary>Ranked contextual insight produced by Neuromathway (symbolic rules + vector/GAT attention).</summary>
public sealed record NeuromathwayInsight(
    string NodeId,
    string Kind,
    string Label,
    double AttentionScore,
    string Reason,
    IReadOnlyList<string> RelatedNodes);

/// <summary>Output of a Neuromathway pass: graph summary, ranked insights, and recommended next tool/action.</summary>
public sealed record NeuromathwaySummary(
    string Architecture,
    int NodeCount,
    int EdgeCount,
    double LatencyMs,
    string RecommendedAction,
    IReadOnlyList<NeuromathwayInsight> TopInsights);

/// <summary>
/// Static Neuro-Symbolic Architecture ("Neuromathway") for Key-View:
/// - Symbolic layer: deterministic governance, posture and POPIA invariants.
/// - Neural / Vector + 1-hop Graph Attention (GAT) layer: sparse cosine vector similarity + message passing
///   over the credential/service/CLI/AI-footprint graph.
/// - Cookie/context hint support: biases attention toward what the user was viewing without storing PII.
/// - Zero external calls, sub-millisecond execution, zero AI slowdown.
/// </summary>
public static class NeuromathwayEngine
{
    public const string ArchitectureName = "Ionity Static Neuro-Symbolic Neuromathway (Symbolic + Vector + 1-hop GAT)";

    public static NeuromathwaySummary Analyze(ScanReport report, string? contextHint = null, int topK = 6)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var nodes = new List<GraphNode>();
        var edges = new List<GraphEdge>();

        // 1) Build entity nodes from the scan (metadata only)
        foreach (var k in report.Keys)
        {
            double w = k.Scope == KeyScope.Machine ? 0.95 : k.Category == KeyCategory.Ai ? 0.80 : 0.55;
            var tags = new List<string> { "key", k.Category.ToString().ToLowerInvariant(), k.Scope.ToString().ToLowerInvariant() };
            if (!string.IsNullOrEmpty(k.Provider)) tags.Add(k.Provider!.ToLowerInvariant());
            nodes.Add(new GraphNode($"key:{k.Name}", "Key", k.Name, w, tags));
        }

        foreach (var s in report.SshKeys)
        {
            double w = s.HasPrivateKey && !s.Encrypted ? 0.90 : 0.45;
            nodes.Add(new GraphNode($"ssh:{s.Name}", "SSH", s.Name, w, new[] { "ssh", s.Algorithm.ToLowerInvariant(), s.Encrypted ? "encrypted" : "unencrypted" }));
        }

        foreach (var c in report.Certificates)
        {
            double w = c.IsExpired ? 0.95 : (c.DaysRemaining is >= 0 and <= 30 ? 0.82 : 0.35);
            nodes.Add(new GraphNode($"cert:{c.Name}", "Cert", c.Name, w, new[] { "cert", c.Format.ToLowerInvariant(), c.IsExpired ? "expired" : "valid" }));
        }

        foreach (var svc in report.Services)
        {
            double w = svc.IsExposedToNetwork ? 0.88 : 0.40;
            nodes.Add(new GraphNode($"svc:{svc.Port}", "Localhost", $"{svc.Service} :{svc.Port}", w,
                new[] { "localhost", svc.IsExposedToNetwork ? "exposed" : "loopback", svc.Service.ToLowerInvariant() }));
        }

        foreach (var ai in report.AiTools.Where(t => t.Present))
        {
            double w = ai.Running ? 0.78 : 0.58;
            nodes.Add(new GraphNode($"ai:{ai.Id}", "ShadowAI", ai.Name, w, new[] { "ai", "shadow-ai", ai.Category.ToLowerInvariant(), ai.Running ? "running" : "present" }));
        }

        foreach (var cli in report.Connectors.Where(c => c.Active))
        {
            nodes.Add(new GraphNode($"cli:{cli.Id}", "CLI", cli.Name, 0.50, new[] { "cli", cli.Category.ToLowerInvariant(), "connected" }));
        }

        // 2) Symbolic relation edges (connects co-occurring AI keys, runtimes, localhost ports & CLIs)
        foreach (var ai in report.AiTools.Where(t => t.Present))
        {
            if (ai.Id == "ollama")
            {
                if (report.Services.Any(s => s.Port == 11434))
                    edges.Add(new GraphEdge("ai:ollama", "svc:11434", "hosts_port", 0.92));
                if (report.Connectors.Any(c => c.Id == "ollama" && c.Active))
                    edges.Add(new GraphEdge("ai:ollama", "cli:ollama", "cli_connector", 0.80));
            }
            if (ai.Id.StartsWith("key:", StringComparison.Ordinal))
                edges.Add(new GraphEdge($"ai:{ai.Id}", ai.Id, "ai_provider_key", 0.88));
        }

        foreach (var cli in report.Connectors.Where(c => c.Active))
        {
            if (cli.Id is "github-cli" or "git")
            {
                foreach (var ssh in report.SshKeys.Where(s => s.HasPrivateKey))
                    edges.Add(new GraphEdge($"cli:{cli.Id}", $"ssh:{ssh.Name}", "authenticates_with", 0.75));
            }
            if (cli.Id is "firebase" or "gcloud")
            {
                foreach (var k in report.Keys.Where(k => k.Category == KeyCategory.Cloud))
                    edges.Add(new GraphEdge($"cli:{cli.Id}", $"key:{k.Name}", "cloud_scope", 0.72));
            }
        }

        // 3) Vector cosine boost from contextHint (e.g. cookie preference or query terms)
        var queryTokens = Tokenize(contextHint);
        var byId = nodes.ToDictionary(n => n.Id, StringComparer.OrdinalIgnoreCase);
        var adj = new Dictionary<string, List<(string Neighbor, string Rel, double W)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in edges)
        {
            if (!adj.TryGetValue(e.From, out var a)) adj[e.From] = a = new();
            a.Add((e.To, e.Relation, e.Weight));
            if (!adj.TryGetValue(e.To, out var b)) adj[e.To] = b = new();
            b.Add((e.From, e.Relation, e.Weight));
        }

        // 4) 1-hop Graph Attention (GAT) aggregation
        var insights = new List<NeuromathwayInsight>();
        foreach (var n in nodes)
        {
            double vecBoost = queryTokens.Count == 0 ? 0.0 : CosineSimilarity(queryTokens, n.Tags) * 0.35;
            double neighborSignal = 0.0;
            var related = new List<string>();
            if (adj.TryGetValue(n.Id, out var nbrs) && nbrs.Count > 0)
            {
                double weightSum = 0.0;
                foreach (var (nbId, rel, w) in nbrs)
                {
                    if (!byId.TryGetValue(nbId, out var nb)) continue;
                    double att = Math.Exp(w * nb.BaseWeight);
                    neighborSignal += att * nb.BaseWeight;
                    weightSum += att;
                    related.Add($"{nb.Label} ({rel})");
                }
                if (weightSum > 0) neighborSignal /= weightSum;
            }

            double finalScore = Math.Round(Math.Clamp(n.BaseWeight * 0.65 + neighborSignal * 0.25 + vecBoost, 0.0, 1.0), 3);
            string reason = BuildReason(n, related.Count, vecBoost > 0);
            insights.Add(new NeuromathwayInsight(n.Id, n.Kind, n.Label, finalScore, reason, related));
        }

        var top = insights.OrderByDescending(i => i.AttentionScore).ThenBy(i => i.Label, StringComparer.OrdinalIgnoreCase).Take(Math.Max(1, topK)).ToList();
        string rec = report.Posture?.Recommendations.FirstOrDefault()
                     ?? (top.Count > 0 ? $"Inspect {top[0].Label} ({top[0].Kind})" : "Environment clean — no action required.");

        sw.Stop();
        return new NeuromathwaySummary(ArchitectureName, nodes.Count, edges.Count, Math.Round(sw.Elapsed.TotalMilliseconds, 2), rec, top);
    }

    /// <summary>
    /// Exports POPIA de-identified JSONL records for Knowledge Distillation via Supervised Fine-Tuning (SFT)
    /// with LoRA/QLoRA. Stored in a SEPARATE directory away from operational logs and user accounts.
    /// Returns the written file path and record count.
    /// </summary>
    public static (string FilePath, int RecordCount) ExportDeidentifiedSftDataset(ScanReport report, string? outputDirectory = null)
    {
        var dir = outputDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KeyView", "ml-raw-deidentified");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"keyview-sft-lora-{report.ScannedAt:yyyyMMdd}.jsonl");

        var summary = Analyze(report);
        var records = new List<object>();

        // 1) Posture reasoning pair
        if (report.Posture is { } p)
        {
            var findingsText = p.Findings.Count == 0
                ? "No risks detected."
                : string.Join("; ", p.Findings.Select(f => PopiaDeidentifier.Deidentify($"{f.Severity}: {f.Title} (-{f.Deduction})")));
            var fixesText = p.Recommendations.Count == 0
                ? "Maintain current hygiene."
                : string.Join(" ", p.Recommendations.Select(PopiaDeidentifier.Deidentify));

            records.Add(new
            {
                schema = "ionity-sft-lora-v1",
                governance = PopiaDeidentifier.GovernanceNote,
                task = "posture_triage",
                instruction = "Evaluate workstation credential and service posture from metadata only and prioritise fixes.",
                input = $"keys={report.ActiveKeyCount}, ai_keys={report.AiKeyCount}, ssh={report.SshKeyCount}, certs={report.CertificateCount}, env_files={report.EnvironmentFileCount}, localhost_services={report.LocalServiceCount}, cli_active={report.ActiveConnectorCount}, net_online={report.NetworkAvailable}",
                output = $"Score {p.Score}/100 (Grade {p.Grade}). Findings: {findingsText} Recommended fixes: {fixesText}",
            });
        }

        // 2) Neuromathway GAT routing pair
        if (summary.TopInsights.Count > 0)
        {
            var topLine = string.Join("; ", summary.TopInsights.Select(i => PopiaDeidentifier.Deidentify($"{i.Kind}:{i.Label} (score={i.AttentionScore})")));
            records.Add(new
            {
                schema = "ionity-sft-lora-v1",
                governance = PopiaDeidentifier.GovernanceNote,
                task = "neuromathway_gat_routing",
                instruction = "Rank the highest-attention security and AI-footprint entities on this workstation using graph relations.",
                input = $"nodes={summary.NodeCount}, edges={summary.EdgeCount}, ai_tools={report.AiToolCount}",
                output = $"Top entities: {topLine}. Next action: {PopiaDeidentifier.Deidentify(summary.RecommendedAction)}",
            });
        }

        var lines = records.Select(r => JsonSerializer.Serialize(r));
        File.AppendAllLines(path, lines);
        return (path, records.Count);
    }

    private static string BuildReason(GraphNode n, int relCount, bool matchedContext)
    {
        var parts = new List<string>();
        if (n.BaseWeight >= 0.85) parts.Add("high symbolic priority");
        else if (n.BaseWeight >= 0.65) parts.Add("elevated priority");
        else parts.Add("standard signal");
        if (relCount > 0) parts.Add($"{relCount} graph link{(relCount == 1 ? "" : "s")}");
        if (matchedContext) parts.Add("matches current context");
        return string.Join(" · ", parts);
    }

    private static HashSet<string> Tokenize(string? text)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return set;
        foreach (var tok in text.Split(new[] { ' ', ',', ';', ':', '/', '\\', '-', '_' }, StringSplitOptions.RemoveEmptyEntries))
            if (tok.Length >= 2) set.Add(tok.Trim());
        return set;
    }

    private static double CosineSimilarity(HashSet<string> q, IReadOnlyList<string> tags)
    {
        if (q.Count == 0 || tags.Count == 0) return 0;
        int overlap = 0;
        foreach (var t in tags) if (q.Contains(t)) overlap++;
        return overlap / (Math.Sqrt(q.Count) * Math.Sqrt(tags.Count));
    }
}
