<p align="center">
  <img src="assets/branding/keyview-orb-256.png" alt="Key-View orb" width="140" />
</p>

<h1 align="center">Key-View <sub><sup>by Ionity Global</sup></sub></h1>

<p align="center">
  <strong>The floating KEYS orb for Windows — see every active API key, AI key and CLI connector on your PC, locally and privately.</strong>
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-2ee6a6?style=flat-square" /></a>
  <img alt="Version" src="https://img.shields.io/badge/version-1.3.0--signal-00d2ff?style=flat-square" />
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-3366ff?style=flat-square&logo=windows" />
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet" />
  <a href="OPEN-SOURCE-CERTIFICATE.md"><img alt="Open Source Certificate" src="https://img.shields.io/badge/Open%20Source-Certificate-9b7bff?style=flat-square" /></a>
</p>

<p align="center">
  <a href="https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/latest"><strong>⬇ Download for Windows</strong></a>
  &nbsp;·&nbsp;
  <a href="https://key-scan.ionity.co.za"><strong>key-scan.ionity.co.za</strong></a>
  &nbsp;·&nbsp;
  <a href="OPEN-SOURCE-CERTIFICATE.md">Open Source Certificate</a>
</p>

---

## Documentation

- **[docs/POC.md](docs/POC.md)** - proof of concept: what is proven, evidence, 5-minute demo script, architecture, limits.
- **[docs/PRODUCT-DESCRIPTION.md](docs/PRODUCT-DESCRIPTION.md)** - full product description: positioning, features, privacy, audiences, specs, links.
- **[docs/docx/](docs/docx/)** — official Ionity template editions (Word .docx): `Key-View_POC_IONITY-ION-POC-KV-2026-001_v1.0.docx` and `Key-View_Product-Description_IONITY-ION-PD-KV-2026-001_v1.0.docx` (built from the Ionity 2026 official Word template with `tools/build-docx.py`).
- **[poc/README.md](poc/README.md)** - runnable POC runner (poc\run-poc.ps1) and [sanitised sample scan output](poc/sample-output.json).
- **[docs/RELEASE_NOTES_v1.3.0.md](docs/RELEASE_NOTES_v1.3.0.md)** - latest release notes.
- **[OPEN-SOURCE-CERTIFICATE.md](OPEN-SOURCE-CERTIFICATE.md)** - open source certificate (IONITY-OSS-KV-2026-001).

## What is Key-View?

**Key-View by Ionity Global** is a small, open-source desktop utility for **Windows and Linux**. It puts a
floating **KEYS** orb on top of your windows — throw it and it bounces around the desktop — showing at a
glance how many API keys, AI keys, **SSH keys**, **certificates**, **.env files** and CLI connectors are
on your machine. Click the orb for a clean panel with a **dropdown filter** by type/category and WHERE
details for every item.

Click the orb to open the **Key-View panel**. Click any key row to see **where it lives** — the registry
hive or session scope, its category, value length and a short fingerprint. Click a CLI connector to see
its executable, config evidence and session state.

> **Privacy promise:** Key-View never displays, stores, logs or transmits secret values.
> The scan is 100% offline — no network calls, no commands executed, no telemetry.

<p align="center">
  <img src="assets/screenshots/panel-detail.png" alt="Key-View panel with a key selected showing WHERE it lives, and a CLI connector expanded" width="458" />
</p>

## Features

| | Feature |
|---|---|
| 🧠 | **Smart detection** — recognises secrets by **value shape** even when the variable name looks innocent: `sk-proj-…`, `sk-ant-…`, `sk_live_…`, `ghp_…`, `github_pat_…`, `glpat-…`, `xoxb-…`, `AIza…`, `AKIA…`, `gsk_…`, `hf_…`, `npm_…`, `SG.`, JWTs (`eyJ…`), PEM private-key blocks, Slack/Discord webhooks and credentialed connection strings (`postgres://user:pass@host`). |
| 🗂 | **Dropdown filter** — categorise everything from the **KEYS & CREDENTIALS** dropdown: All types · Environments · AI keys · SSH keys · Certificates · Env files · Cloud · DevOps & tools · Payments · Messaging · Database — each with live counts. |
| 🔐 | **SSH keys** — scans `~/.ssh` for private/public keys, shows algorithm, encryption state (header only), OpenSSH SHA256 fingerprint and comment. Private key material is never stored or shown. |
| 📜 | **Certificates** — Windows certificate store (CurrentUser\\My) and local `.crt` / `.cer` / `.pem` / `.der` / `.pfx` / `.p12` files with subject, issuer, expiry, days left, thumbprint and private-key flag. PFX containers are listed without being unlocked. |
| 📄 | **Environment files** — finds `.env`, `.env.*` and `*.env` project files and shows variable names + count only. Values are never stored or shown. |
| 🪀 | **Throw & bounce** — grab the orb and throw it: it flies with your release velocity, bounces off the desktop edges with restitution and drag, then settles and remembers its spot. |
| 🐧 | **Linux build & installer** — cross-platform Avalonia app, portable `tar.gz` with `install.sh` (`--user` supported), Debian/Ubuntu `.deb`, full hicolor icon pack (16–1024 px + scalable + symbolic) and a freedesktop `.desktop` launcher. |
| 📜 | **Activity log** — persistent local log (`activity-log.jsonl`) of every sensed key, SSH key, certificate, .env file, CLI connector, localhost service and network state, with **status, description and uptime** (`DETECTED · CONNECTED · OPENED · CHANGED · DISCONNECTED · CLOSED · REMOVED · ONLINE · OFFLINE`). |
| 🌐 | **Localhost services & network** — lists listening TCP services (Ollama, Vite, Node, PostgreSQL, Redis, SMB …) with **LOCALHOST vs EXPOSED** and **HTTP/TCP** chips, endpoint WHERE cards, and `net online/offline` status — works with or without network access. |
| 🛡️ | **Posture score & fixes** — 0–100 hygiene score (A–F) from real risks: machine-scope secrets, unclassified high-entropy tokens, unencrypted SSH keys, expired/expiring certificates, services exposed to the LAN, `.env` files with credentials and Shadow-AI oversight — with prioritised fixes. |
| 🤖 | **Shadow-AI footprint** — offline discovery of AI assistants & agent IDEs (Claude Code, OpenCode, Codex, Gemini CLI, Aider, Cursor, Windsurf, Zed, Cline, Roo Code, Continue, Copilot extensions), local runtimes with model inventory (Ollama, LM Studio, Jan, GPT4All, llama.cpp), AI provider keys and local AI services. |
| 🔌 | **MCP server for AI agents** — `--mcp` serves JSON-RPC tools (`keyview_scan`, `keyview_posture`, `keyview_localhost`, `keyview_ai_footprint`, `keyview_cli_connectors`, `keyview_activity_log`) over stdio; metadata only, never values. |
| 🧾 | **Audit report export** — `--report <file>` writes a sanitised Markdown posture / AI-footprint / credential report (no values). |
| 🔵 | **Floating KEYS orb** — always-on-top, draggable orb showing the active key count and the AI key count. Position is remembered. Right-click for *Open · Rescan · About · Exit*. |
| 🔑 | **Active environment keys** — scans Windows **User** (`HKCU\Environment`), **Machine** (`HKLM\...\Session Manager\Environment`) and **Session** (process) scopes. Shows scope, category, source, value length and a short SHA-256 fingerprint. |
| 🤖 | **AI provider awareness** — recognises OpenAI, Azure OpenAI, Anthropic, Google Gemini / AI, DeepSeek, OpenRouter, Groq, Mistral AI, Cohere, Perplexity, xAI, Together, Fireworks, Replicate, Hugging Face, Voyage AI, Cerebras, DeepInfra, SambaNova, AI21, Jina, LangSmith and Pinecone keys. |
| 🖱 | **Click → see where** — select a key to expand a *WHERE* card with its location, scope and provider; select a CLI connector to see its executable path, evidence file and session state. |
| 🧩 | **CLI connectors machine-wide** — detects 18 CLIs on `PATH` and checks their local session stores offline. Active connectors are sorted first and the orb/panel/tray show the active count. |
| 🔒 | **Private by design** — no secret value is ever placed on a result object; only metadata is returned. Offline file checks only; no CLI processes are spawned. |
| 🎨 | **Ionity obsidian-glass design** — custom-drawn UI in the Ionity palette (`#3366FF → #00D2FF` orbit gradient), official node mark from `index.ionity.co.za`, bespoke orb icons in every size (16–1024 px, multi-resolution `.ico`). Per-monitor DPI aware. |
| 📄 | **Open source** — MIT License with a signed **Open Source Certificate** (`IONITY-OSS-KV-2026-001`) and a public repository containing just the program. |

### CLI connectors detected

| Category | Connectors |
|---|---|
| Source control | GitHub CLI (`gh`), Git |
| Cloud & deploy | Firebase CLI, Google Cloud SDK (`gcloud`), Azure CLI (`az`), AWS CLI (`aws`), Vercel, Netlify, Wrangler (Cloudflare), Supabase |
| AI & agents | Claude Code, OpenCode, Ollama |
| Runtime / packages | Docker, npm |
| Infrastructure | kubectl, Terraform |
| Payments | Stripe CLI |

All detection is evidence-based and local: executable presence on `PATH` plus the tool's own config /
session file (for example `~/.config/configstore/firebase-tools.json`, `%APPDATA%\gcloud\credentials.db`,
`~/.claude/.credentials.json`). Emails are shown only where the tool itself stores them in clear profile
metadata; tokens are **never** read into results.

## Download

**[⬇ Latest release on GitHub](https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/latest)**

- `Key-View-v1.3.0-win-x64.zip` — portable, self-contained Windows x64 build. Unzip, run `KeyView.App.exe`.
- `Key-View-v1.3.0-linux-x64.tar.gz` — Linux x64 portable build with `install.sh` / `uninstall.sh`, icon pack and `.desktop` launcher. Run `./install.sh` (or `./install.sh --user`), then launch **Key-View** from your menu or run `keyview`.
- `keyview_1.3.0_amd64.deb` — Debian / Ubuntu installer (`sudo apt install ./keyview_1.3.0_amd64.deb`).
- `SHA256SUMS.txt` / `SHA256SUMS-linux.txt` — checksums for the release assets.
- Source code is included in the repository and in GitHub's source archive for the tag.

**Requirements:** Windows 10 (build 19041 / 2004) or later, Windows 11, 64-bit. No installer, no admin
rights, no .NET installation needed (self-contained build).

## Quick start (from source)

```powershell
# Build everything + run the 67 unit tests
dotnet test Key-View.slnx -c Release

# Run the app
dotnet run --project src\KeyView.App\KeyView.App.csproj -c Release

# Portable Windows release build
.\tools\publish.ps1

# Linux release build (tar.gz + .deb with icon pack + .desktop)
.\tools\publish-linux.ps1
```

### Command-line switches

| Switch | Purpose |
|---|---|
| `--version` | Prints product metadata and exits. |
| `--scan` | Headless smoke test: runs a real local scan and prints the metadata-only `ScanReport` as JSON (no secret values), then exits. |
| `--preview <dir>` | Offline visual smoke test: renders the orb, panel (keys, detail, dropdown, AI footprint) and About card with clearly-labelled sample data to PNG files. |
| `--mcp` | MCP server over stdio (JSON-RPC lines) for AI agents — tools return metadata-only JSON: `keyview_scan`, `keyview_posture`, `keyview_localhost`, `keyview_ai_footprint`, `keyview_cli_connectors`, `keyview_activity_log`. |
| `--report [file]` | Runs a scan and writes a sanitised Markdown report (posture, AI footprint, keys, SSH, certificates, .env, localhost, CLI, activity log) to the file or stdout. |

### Smoke test

```powershell
.\tools\smoke-test.ps1
```

Runs the 67 unit tests, the headless `--scan` JSON validation, the offline `--preview` render check
(5 PNGs including the dropdown filter) and (optionally, `-Live`) a 3-second live launch check. The
Avalonia Linux build is smoke-tested in CI on `ubuntu-latest` (`--version`, `--scan`, `dpkg-deb --info`).

## How it works

```
KeyView.Core
 ├─ KeyClassifier          name → category / AI provider / secret-name heuristic
 ├─ EnvironmentKeyScanner  User + Machine + Session env scopes → KeyFinding metadata
 ├─ CliScanner             18 offline probes: PATH executable + local session/config evidence
 └─ KeyViewScanner         ScanReport { Keys, Connectors, counts, timestamp }

KeyView.App (WinForms, .NET 10)
 ├─ OrbForm      custom-painted circular orb, always-on-top, drag + click + menu, animated orbit
 ├─ PanelForm    single custom-painted surface: hero gauge, key rows, CLI rows, WHERE cards
 ├─ AboutForm    metadata card with links to site, repo, certificate and licence
 └─ TrayAppContext  tray icon, 30-second refresh timer, state persistence (%LOCALAPPDATA%\KeyView)
```

**What "active" means**

- A key is active when a matching environment variable has a non-empty value in at least one scope.
- Scope precedence for *where it lives*: **User** → **Machine** → **Session-only**.
- Values are read only to confirm they are non-empty and to compute an 8-character SHA-256 fingerprint.
- `KeyFinding` and `CliConnector` contain no secret fields — tests assert serialized output never contains
  fixture secrets.

## Repository layout

```
Key-View/
├─ src/
│  ├─ KeyView.Core/          scanner library (models, classifier, env scanner, CLI scanner)
│  └─ KeyView.App/           Windows desktop app (WinForms, orb, panel, about, tray)
├─ src/KeyView.App.Avalonia/ cross-platform UI (Linux/Windows/macOS) sharing KeyView.Core
├─ site/                     static site for key-scan.ionity.co.za (GitHub Pages)
├─ assets/
│  ├─ branding/              bespoke orb icons (SVG master + PNG 64–1024 + .ico) + official Ionity marks
│  └─ screenshots/           app preview renders
├─ docs/                     release notes, Open Source Certificate (SVG)
├─ packaging/linux/          keyview.desktop, install.sh, uninstall.sh
├─ assets/icon-pack/hicolor/ Linux icon pack (16–1024 px PNG + scalable + symbolic SVG)
├─ tests/KeyView.Core.Tests/ 67 xUnit tests (smart shape detection, env scopes, SSH, certs, .env, CLI, privacy)
├─ tools/                    icon renderer, OG image generator, publish (Windows + Linux) + smoke-test scripts
├─ .github/workflows/        CI build/release + GitHub Pages deploy
├─ LICENSE                   MIT License
├─ OPEN-SOURCE-CERTIFICATE.md
└─ Key-View.slnx
```

## Website

The static landing page lives in [`site/`](site/) and is published to **<https://key-scan.ionity.co.za>**
via GitHub Pages (`site/CNAME` → `key-scan.ionity.co.za`). It links to this GitHub repository and the
release downloads. Brand assets are sourced from `https://index.ionity.co.za/assets/official/`
(node mark, favicon, wordmark) and stored in `site/assets/official/`.

## Product metadata

| Field | Value |
|---|---|
| Product | Key-View by Ionity Global |
| Description | Floating KEYS orb that shows active API / AI keys and CLI connectors on your machine, locally and privately. |
| Version | 1.3.0 — "Shadow AI & Posture" |
| Company | Ionity Global (Pty) Ltd |
| Author | Johan Wilhelm van Antwerp — Ionity Global |
| Copyright | © 2018–2026 Antwerp Designs \| Ionity Global (Pty) Ltd. MIT Licensed. |
| License | MIT (`LICENSE`) · Open Source Certificate `IONITY-OSS-KV-2026-001` |
| Repository | <https://github.com/Ionity-Global-Pty-Ltd/Key-View> |
| Website | <https://key-scan.ionity.co.za> |

## License

Key-View is **open source** under the [MIT License](LICENSE). See also the
[Open Source Certificate](OPEN-SOURCE-CERTIFICATE.md) and its
[sealed visual edition](docs/open-source-certificate.svg).

The MIT License covers the Key-View source code. The **Key-View**, **Ionity Global**, **Ionity** and
**AEDi** names and logos are marks of Ionity Global (Pty) Ltd; official Ionity brand assets from
`index.ionity.co.za` remain the property of Ionity Global (Pty) Ltd.

---

*Built with ❤️ by Johan Wilhelm van Antwerp — Ionity Global (Pty) Ltd*
