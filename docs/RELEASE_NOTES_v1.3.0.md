# Key-View by Ionity Global — v1.3.0 "Shadow AI & Posture"

**Released:** 24 December 2026 · **License:** MIT · **Open Source Certificate:** `IONITY-OSS-KV-2026-001`

## What's new in v1.3.0

### 🛡️ Posture Score & Fixes (0–100, grade A–F)
- Deterministic security & hygiene score computed locally from the scan (metadata only):
  - secrets stored in the **Machine** environment scope (−12 each)
  - unclassified high-entropy tokens (−4 each)
  - **unencrypted SSH private keys** (−10 each)
  - **expired certificates** (−12 each) and certificates **expiring within 30 days** (−6 each)
  - services **listening on all interfaces** (−6 each, extra −8 when sensitive ports like RDP/SMB/DB/SSH are exposed)
  - `.env` files carrying credential-like variables (−4 each)
  - informational **Shadow-AI governance** note when AI keys + AI tools are present
- New **POSTURE & FIXES** panel section: grade ring (A/B/C/D/E/F), score, headline, top findings with severity + deduction chips and prioritised **FIX** rows. Hero status line shows `Posture NN/100 Grade`.

### 🤖 Shadow-AI Footprint discovery (market trend: Shadow AI governance)
- New dropdown filter **AI footprint (Shadow AI)** and **AI FOOTPRINT · SHADOW AI** panel section.
- Offline detection of:
  - **Assistant CLIs**: Claude Code, OpenCode, OpenAI Codex CLI, Gemini CLI, Aider, Goose, Amp
  - **IDE / Agent apps**: Cursor, Windsurf, Zed, Cline, Roo Code, Continue, GitHub Copilot (extension folders for VS Code / Cursor / Windsurf)
  - **Local runtimes + model inventory**: Ollama (reads `~/.ollama/models` manifests, e.g. `llama3:8b`), LM Studio, Jan, GPT4All, llama.cpp
  - **Provider keys**: every AI-category environment key (provider + scope + fingerprint)
  - **AI services**: Ollama :11434, LM Studio :1234, Gradio / SD WebUI :7860, Open WebUI
- Each item shows category chip (`CLI · IDE · RUNTIME · AI KEY · SERVICE`), `PRESENT / RUNNING` state and WHERE card.

### 🔌 MCP server — agent-ready (market trend: MCP-native tools)
- `KeyView.App.exe --mcp` (and `keyview --mcp` on Linux) speaks **Model Context Protocol** over stdio JSON-RPC (initialize, ping, tools/list, tools/call).
- Tools: `keyview_scan`, `keyview_posture`, `keyview_localhost`, `keyview_ai_footprint`, `keyview_cli_connectors`, `keyview_activity_log` — metadata only, values never exposed.

### 🧾 Sanitised audit report export
- `KeyView.App.exe --report <file.md>` writes a Markdown report: posture, fixes, AI footprint, env keys, SSH keys, certificates, `.env` files, localhost services, CLI connectors and recent activity log.

### 🧪 Quality
- **67 unit tests passing** (added posture scoring, Shadow-AI footprint, MCP handler, report writer tests).
- Preview renders now include `panel-ai.png` (AI footprint filter view).
- Windows + Linux packages rebuilt and verified in CI.

## Release assets

| Asset | Platform |
|---|---|
| `Key-View-v1.3.0-win-x64.zip` | Windows 10/11 x64 portable |
| `Key-View-v1.3.0-linux-x64.tar.gz` | Linux x64 portable + `install.sh` / icon pack / `.desktop` |
| `keyview_1.3.0_amd64.deb` | Debian / Ubuntu amd64 installer |
| `SHA256SUMS.txt`, `SHA256SUMS-linux.txt` | Checksums |
