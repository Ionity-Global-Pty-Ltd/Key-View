using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Shadow-AI discovery: finds AI coding assistants, agent IDEs, local AI runtimes (with local model
/// inventory), AI provider keys in the environment and AI services listening locally. Offline — only
/// checks PATH executables and local config/model folders.
/// </summary>
public sealed class AiFootprintScanner
{
    private readonly IScanEnvironment _env;
    private readonly string _home, _appData, _localAppData;

    public AiFootprintScanner(IScanEnvironment env)
    {
        _env = env;
        _home = env.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _appData = env.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _localAppData = env.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }

    public IReadOnlyList<AiToolFinding> Scan(ScanReport report)
    {
        var list = new List<AiToolFinding>();

        void Probe(IScanEnvironment env, string id, string name, string category, string[] exes, string[] exeDirs, string[] dirs, string detail)
        {
            string? path = null;
            foreach (var e in exes) { path = env.FindExecutable(e); if (path is not null) break; }
            bool present = path is not null;
            if (!present)
            {
                foreach (var d in dirs) if (_env.DirectoryExists(d)) { present = true; path = d; break; }
                if (!present) foreach (var d in exeDirs) if (_env.DirectoryExists(d)) { present = true; path = d; break; }
            }
            if (!present) return;
            list.Add(new AiToolFinding(id, name, category, true, false, path, detail));
        }

        // ---- Assistant CLIs
        Probe(_env, "claude-code", "Claude Code", "Assistant CLI", new[] { "claude" }, Array.Empty<string>(), new[] { Path.Combine(_home, ".claude") }, "Anthropic Claude Code terminal assistant");
        Probe(_env, "opencode", "OpenCode", "Assistant CLI", new[] { "opencode" }, Array.Empty<string>(), new[] { Path.Combine(_home, ".local", "share", "opencode") }, "OpenCode terminal coding agent");
        Probe(_env, "codex-cli", "OpenAI Codex CLI", "Assistant CLI", new[] { "codex" }, Array.Empty<string>(), new[] { Path.Combine(_home, ".codex") }, "OpenAI Codex terminal assistant");
        Probe(_env, "gemini-cli", "Gemini CLI", "Assistant CLI", new[] { "gemini" }, Array.Empty<string>(), new[] { Path.Combine(_home, ".gemini") }, "Google Gemini terminal assistant");
        Probe(_env, "aider", "Aider", "Assistant CLI", new[] { "aider" }, Array.Empty<string>(), new[] { Path.Combine(_home, ".aider.conf.yml"), Path.Combine(_home, ".aider") }, "Aider pair-programming CLI");
        Probe(_env, "goose", "Goose", "Assistant CLI", new[] { "goose" }, Array.Empty<string>(), new[] { Path.Combine(_home, ".config", "goose"), Path.Combine(_appData, "Block", "goose") }, "Block Goose local AI agent");
        Probe(_env, "amp", "Amp", "Assistant CLI", new[] { "amp" }, Array.Empty<string>(), new[] { Path.Combine(_home, ".config", "amp") }, "Sourcegraph Amp coding agent");

        // ---- IDE / agent applications
        Probe(_env, "cursor", "Cursor", "IDE / Agent", new[] { "cursor" }, Array.Empty<string>(), new[] { Path.Combine(_home, ".cursor"), Path.Combine(_appData, "Cursor"), Path.Combine(_localAppData, "Programs", "cursor") }, "Cursor AI code editor");
        Probe(_env, "windsurf", "Windsurf", "IDE / Agent", new[] { "windsurf" }, Array.Empty<string>(), new[] { Path.Combine(_home, ".windsurf"), Path.Combine(_home, ".codeium", "windsurf"), Path.Combine(_appData, "Windsurf"), Path.Combine(_localAppData, "Programs", "Windsurf") }, "Windsurf (Codeium) AI editor");
        Probe(_env, "zed", "Zed", "IDE / Agent", new[] { "zed" }, Array.Empty<string>(), new[] { Path.Combine(_appData, "Zed"), Path.Combine(_localAppData, "Zed") }, "Zed editor with agent panel");
        Probe(_env, "cline", "Cline (VS Code extension)", "IDE / Agent", Array.Empty<string>(), Array.Empty<string>(), new[] { Path.Combine(_appData, "Code", "User", "globalStorage", "saoudrizwan.claude-dev") }, "Cline autonomous coding agent inside VS Code");
        Probe(_env, "roo-code", "Roo Code (VS Code extension)", "IDE / Agent", Array.Empty<string>(), Array.Empty<string>(), new[] { Path.Combine(_appData, "Code", "User", "globalStorage", "rooveterinaryinc.roo-cline") }, "Roo Code agent inside VS Code");
        Probe(_env, "continue-dev", "Continue (VS Code extension)", "IDE / Agent", Array.Empty<string>(), Array.Empty<string>(), new[] { Path.Combine(_home, ".continue") }, "Continue open-source AI code assistant");
        Probe(_env, "copilot-vscode", "GitHub Copilot (VS Code)", "IDE / Agent", Array.Empty<string>(), Array.Empty<string>(), new[] { Path.Combine(_localAppData, "github.copilot") }, "GitHub Copilot extension data");

        // VS Code / Cursor extension folders with AI extension names
        foreach (var extRoot in new[] { Path.Combine(_home, ".vscode", "extensions"), Path.Combine(_home, ".cursor", "extensions"), Path.Combine(_home, ".windsurf", "extensions") })
        {
            if (!_env.DirectoryExists(extRoot)) continue;
            foreach (var dir in _env.ListDirectories(extRoot))
            {
                var n = Path.GetFileName(dir).ToLowerInvariant();
                string? label = null, id = null;
                if (n.StartsWith("github.copilot-chat") || n.StartsWith("github.copilot-")) { label = "GitHub Copilot"; id = "ext-copilot"; }
                else if (n.StartsWith("anthropic.claude-code")) { label = "Claude Code (extension)"; id = "ext-claude-code"; }
                else if (n.StartsWith("continue.continue")) { label = "Continue (extension)"; id = "ext-continue"; }
                else if (n.StartsWith("saoudrizwan.claude-dev")) { label = "Cline (extension)"; id = "ext-cline"; }
                else if (n.StartsWith("codeium.codeium") || n.StartsWith("codeium.windsurf")) { label = "Codeium / Windsurf (extension)"; id = "ext-codeium"; }
                else if (n.StartsWith("amazonwebservices.amazon-q")) { label = "Amazon Q (extension)"; id = "ext-amazon-q"; }
                else if (n.StartsWith("tabnine.tabnine")) { label = "Tabnine (extension)"; id = "ext-tabnine"; }
                else if (n.StartsWith("sourcegraph.cody")) { label = "Sourcegraph Cody (extension)"; id = "ext-cody"; }
                if (label is null || id is null) continue;
                if (list.Any(x => x.Id == id)) continue;
                list.Add(new AiToolFinding(id, label, "IDE / Agent", true, false, dir, $"AI extension in {Path.GetFileName(Path.GetDirectoryName(extRoot))}"));
            }
        }

        // ---- Local runtimes + model inventory
        var ollamaExe = _env.FindExecutable("ollama");
        var ollamaDir = Path.Combine(_home, ".ollama");
        var ollamaModelsDir = Path.Combine(ollamaDir, "models");
        var ollamaModels = ListOllamaModels(ollamaModelsDir);
        bool ollamaRunning = report.Services.Any(s => s.Port == 11434);
        if (ollamaExe is not null || _env.DirectoryExists(ollamaDir) || ollamaRunning)
        {
            string detail = ollamaModels.Count > 0 ? $"Local AI runtime — models: {string.Join(", ", ollamaModels.Take(8))}{(ollamaModels.Count > 8 ? ", …" : "")}" : "Local AI runtime (Ollama)";
            list.Add(new AiToolFinding("ollama", "Ollama", "Local runtime", true, ollamaRunning, ollamaExe ?? ollamaDir, detail));
        }

        bool lmStudioRunning = report.Services.Any(s => s.Port == 1234);
        var lmDirs = new[] { Path.Combine(_home, ".lmstudio"), Path.Combine(_home, ".cache", "lm-studio"), Path.Combine(_home, ".cache", "lmstudio") };
        var lmModels = ListModelDirs(new[] { Path.Combine(_home, ".lmstudio", "models"), Path.Combine(_home, ".cache", "lm-studio", "models") });
        var lmExe = _env.FindExecutable("lms") ?? _env.FindExecutable("lmstudio");
        if (lmExe is not null || lmDirs.Any(_env.DirectoryExists) || lmStudioRunning)
            list.Add(new AiToolFinding("lm-studio", "LM Studio", "Local runtime", true, lmStudioRunning, lmExe ?? lmDirs.FirstOrDefault(_env.DirectoryExists),
                lmModels.Count > 0 ? $"Local AI runtime — models: {string.Join(", ", lmModels.Take(8))}" : "Local AI desktop runtime"));

        var janDir = Path.Combine(_home, "jan");
        var janExe = _env.FindExecutable("jan");
        if (janExe is not null || _env.DirectoryExists(janDir))
            list.Add(new AiToolFinding("jan", "Jan", "Local runtime", true, false, janExe ?? janDir, "Jan local AI desktop runtime"));

        var gpt4allExe = _env.FindExecutable("gpt4all");
        var gpt4allDir = Path.Combine(_appData, "nomic.ai", "GPT4All");
        if (gpt4allExe is not null || _env.DirectoryExists(gpt4allDir))
            list.Add(new AiToolFinding("gpt4all", "GPT4All", "Local runtime", true, false, gpt4allExe ?? gpt4allDir, "GPT4All offline local LLM runtime"));

        var llamaExe = _env.FindExecutable("llama-cli") ?? _env.FindExecutable("llama-server");
        if (llamaExe is not null)
            list.Add(new AiToolFinding("llama-cpp", "llama.cpp", "Local runtime", true, false, llamaExe, "llama.cpp local inference binaries on PATH"));

        // ---- AI services currently listening
        foreach (var s in report.Services)
        {
            if (s.Port == 11434 && !list.Any(x => x.Id == "ollama")) list.Add(new AiToolFinding("ollama", "Ollama", "Local runtime", true, true, $"127.0.0.1:{s.Port}", "Ollama local AI runtime API (localhost)"));
            else if (s.Port == 1234 && !list.Any(x => x.Id == "lm-studio")) list.Add(new AiToolFinding("lm-studio", "LM Studio", "Local runtime", true, true, $"127.0.0.1:{s.Port}", "LM Studio local server (localhost)"));
            else if (s.Port == 7860) list.Add(new AiToolFinding("gradio", "Gradio / SD WebUI", "AI service", true, true, $"127.0.0.1:{s.Port}", "Gradio or Stable Diffusion WebUI on localhost"));
            else if (s.Port == 8080 && s.Service.Contains("open-webui", StringComparison.OrdinalIgnoreCase)) list.Add(new AiToolFinding("open-webui", "Open WebUI", "AI service", true, true, $"127.0.0.1:{s.Port}", "Open WebUI local chat interface"));
        }

        // ---- AI provider keys in the environment
        foreach (var k in report.Keys.Where(k => k.Category == KeyCategory.Ai))
        {
            var provider = string.IsNullOrEmpty(k.Provider) ? k.Name : k.Provider!;
            list.Add(new AiToolFinding($"key:{k.Name}", $"Key · {provider}", "Provider key", true, false, k.Source,
                $"{k.Name} · {k.Scope} scope · fingerprint {k.Fingerprint}"));
        }
        foreach (var k in report.Keys.Where(k => k.Category == KeyCategory.Ai && k.Provider is null))
        {
            // already added above; no-op (kept for clarity)
        }

        return list
            .OrderBy(t => t.Category)
            .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private List<string> ListOllamaModels(string modelsDir)
    {
        var result = new List<string>();
        if (!_env.DirectoryExists(modelsDir)) return result;
        void Walk(string dir, int depth, string prefix)
        {
            if (depth > 4 || result.Count >= 40) return;
            foreach (var sub in _env.ListDirectories(dir))
            {
                var name = Path.GetFileName(sub);
                if (depth == 3)
                {
                    foreach (var tagFile in _env.ListFiles(sub))
                    {
                        var tag = Path.GetFileName(tagFile);
                        if (tag.Length > 0 && !tag.Contains('.')) result.Add($"{name}:{tag}");
                    }
                }
                Walk(sub, depth + 1, prefix);
            }
        }
        Walk(modelsDir, 0, "");
        if (result.Count == 0)
        {
            // fallback: list top-level folders under models/blobs or models/manifests
            foreach (var d in _env.ListDirectories(modelsDir))
            {
                var n = Path.GetFileName(d);
                if (n != "blobs" && n != "manifests") result.Add(n);
            }
        }
        return result.Distinct().ToList();
    }

    private List<string> ListModelDirs(string[] roots)
    {
        var result = new List<string>();
        foreach (var root in roots)
        {
            if (!_env.DirectoryExists(root)) continue;
            foreach (var d in _env.ListDirectories(root))
            {
                var n = Path.GetFileName(d);
                if (n.StartsWith(".")) continue;
                result.Add(n);
                foreach (var sub in _env.ListDirectories(d))
                {
                    var s = Path.GetFileName(sub);
                    if (!s.StartsWith(".")) result.Add($"{n}/{s}");
                }
            }
        }
        return result.Distinct().Take(40).ToList();
    }
}
