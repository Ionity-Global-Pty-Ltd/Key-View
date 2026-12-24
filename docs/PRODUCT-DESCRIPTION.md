# Key-View by Ionity Global — Product Description

**Product:** Key-View by Ionity Global  
**Version:** 1.3.0 — "Shadow AI & Posture"  
**Company:** Ionity Global (Pty) Ltd · Author: Johan Wilhelm van Antwerp  
**License:** MIT (open source) · Open Source Certificate `IONITY-OSS-KV-2026-001`  
**Platforms:** Windows 10/11 x64 · Linux x64  
**Website:** <https://key-view.ionity.co.za> (alias: <https://key-scan.ionity.co.za>)  
**Repository:** <https://github.com/Ionity-Global-Pty-Ltd/Key-View>  
**Download:** <https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/latest>

---

## 1. At a glance

**Key-View by Ionity Global** is a free, open-source desktop utility that puts a floating **KEYS** orb on top of your windows and shows — at a glance — every active API key, AI key, SSH key, certificate, `.env` file, localhost service and CLI connector on your machine. Click the orb for a clean panel packed with smart detection, a category dropdown, WHERE-details for every item, and a persistent activity log with status, description and uptime.

Grab the orb and **throw it — it bounces** around the desktop. Everything runs **100% locally**: values are never displayed, stored, logged or transmitted.

**One-liner:** *Your keys, at a glance — the floating KEYS orb that senses every key, certificate, localhost service and CLI connector on your PC, open source and 100% local.*

---

## 2. The problem

Developers, AI builders, ops engineers and security-conscious power users accumulate credentials everywhere:

- API keys and AI provider keys hidden in User / Machine / Session environment variables — sometimes under misleading names.
- SSH key pairs, encrypted or not, with public fingerprints nobody checks.
- Certificates (store and file-based) that silently expire.
- Scattered `.env` files in project folders.
- CLI tools logged in with stale or unexpected accounts (GitHub, Google Cloud, Azure, AWS, Firebase, Vercel, Netlify, Wrangler, Supabase, Stripe, Docker, npm, kubectl, Terraform, Claude Code, OpenCode, Ollama).
- Local dev servers and databases (Ollama, Vite, Node, PostgreSQL, Redis, SMB…) exposed to the network by accident.

Existing tools either dump secrets in plain text, require cloud accounts, or only cover one category. **Key-View answers "what credentials and services are live on this machine right now?" in one glance — without showing a single secret.**

---

## 3. Key features

### 🪀 Floating KEYS orb
- Always-on-top, draggable, custom-painted obsidian-glass orb with a sapphire-cyan orbit ring, rotating satellites and live counts.
- Shows the active item count and AI key count.
- **Throw & bounce physics** — release with flick velocity and the orb flies, bounces off the desktop edges (restitution 0.74) with air drag, spins slightly on settling and remembers its final position (`%LOCALAPPDATA%\KeyView\state.json`).
- Click → panel; right-click → Open · Rescan now · About · Exit; tray icon with the same menu; single-instance guard.

### 🧠 Smart detection
- **Environment variables** across Windows **User** (`HKCU\Environment`), **Machine** and **Session** scopes (precedence User → Machine → Session-only).
- **Value-shape detection** recognises secrets even when the variable name is innocent:
  `sk-proj-…`, `sk-svcacct-…`, `sk-ant-…`, `sk_live_…`, `sk_test_…`, `rk_…`, `pk_…`, `ghp_/gho_/ghu_/ghs_/ghr_/github_pat_…`, `glpat-…`, `xoxb-/xoxp-/xapp-…`, Slack & Discord webhooks, `gsk_…`, `hf_…`, `r8_…`, `AIza…`, `AKIA…/ASIA…`, Twilio `AC…/SK…`, `npm_…`, `SG.`, `dop_v1_…`, `shpat_/shpss_…`, `sq0atp-/sq0csp-…`, `pypi-…`, `age1…`, JWTs (`eyJ…`), PEM private-key blocks and credentialed connection strings (`postgres://user:pass@host`).
- **29 known AI provider names** (OpenAI, Azure OpenAI, Anthropic, Gemini, Google AI, DeepSeek, OpenRouter, Groq, Mistral, Cohere, Perplexity, xAI, Together, Fireworks, Replicate, Hugging Face, Voyage AI, Cerebras, DeepInfra, SambaNova, AI21, Jina, LangSmith, Pinecone …).
- **Noise filter** — harness/session variables (`OPENCODE_*`, `PWD`, `GH_PAGER`, `SSH_AUTH_SOCK`, …) are ignored.

### 🔐 SSH keys
- Scans `~/.ssh`: private keys (`id_ed25519`, `id_rsa`, `id_ecdsa`, `id_dsa`, `*.pem`, `*.key`, Putty `.ppk`) and standalone `.pub` keys.
- Algorithm, private/public state, **encryption state** (reads only the OpenSSH container header cipher name), OpenSSH `SHA256:` fingerprint from the public key, comment, path and modified date.
- Private key material is never stored on a result, logged or shown.

### 📜 Certificates
- Windows personal store (`CurrentUser\My`) and local files (`*.crt`, `*.cer`, `*.pem`, `*.der`, `*.pfx`, `*.p12`) in Documents, Desktop, Downloads and common cert folders.
- Subject, issuer, valid-from/valid-to, days remaining, expired flag, thumbprint, private-key presence; duplicate certificates (store + file) are de-duplicated.
- PFX/P12 containers are listed **without being unlocked**.

### 📄 Environment files
- Finds `.env`, `.env.*` and `*.env` in common project locations (home, Documents, Desktop, Downloads — skips `node_modules`, `.git`, `bin`, `obj`, virtualenvs, templates).
- Records **variable names and count only** — values are never stored or displayed.

### 🌐 Localhost services & network
- Lists listening TCP sockets from the OS table (**no traffic is sent**) with descriptions for 30+ ports (Ollama :11434, Vite :5173, Node/Next :3000, Angular :4200, Flask/ASP.NET :5000/:5001, Python/Django/Laravel :8000, proxy/Jenkins :8080, PostgreSQL :5432, MySQL :3306, Redis :6379, MongoDB :27017, Elasticsearch :9200, RabbitMQ :15672, SSH :22, RDP :3389, SMB :445 …).
- **LOCALHOST vs EXPOSED** and **HTTP/TCP** chips; WHERE card with endpoint URL, addresses, scope and service description.
- **Network status** `net online / net offline` in the hero — localhost services are shown **with or without internet access**.

### 🔌 CLI connectors (18, offline)
GitHub CLI, Git, Firebase CLI, Google Cloud SDK (`gcloud`), Azure CLI, AWS CLI, Docker, npm, OpenCode, Claude Code, Ollama, kubectl, Terraform, Vercel, Netlify, Wrangler (Cloudflare), Supabase, Stripe CLI.
- Detection is evidence-based: executable on `PATH` + the tool's own local config/session file (never by executing the tool, never network).
- Status, account where stored in clear profile metadata, executable path, evidence path; active sessions sorted first.

### 🗂 Dropdown filter
`All types · Environments · AI keys · SSH keys · Certificates · Env files · Localhost services · Cloud · DevOps & tools · Payments · Messaging · Database` — live counts, resets selection on change.

### 📍 WHERE cards
Click any row to expand a location card: registry hive / scope / value length + fingerprint + detector; or key type + encryption + fingerprint + comment; or issuer + validity + thumbprint; or variable names; or endpoint + bind + scope + service + network note.

### 📜 Activity log (persistent)
- Local ledger `activity-state.json` + append-only `activity-log.jsonl` in `%LOCALAPPDATA%\KeyView`.
- Tracks every sensed item (env key, SSH key, certificate, .env file, CLI connector, localhost service, network state) with **first seen (uptime)**, **status**, **description**.
- Events only on real change: `DETECTED`, `CONNECTED`, `RECONNECTED`, `DISCONNECTED`, `OPENED`, `CLOSED`, `CHANGED`, `ONLINE`, `OFFLINE`, `REMOVED`.
- Panel section **ACTIVITY LOG** shows the latest events with kind chips (`ENV · AI · SSH · CERT · ENV FILE · LOCAL · CLI · NET`) and uptime chips (`NOW`, `3h 12m`, `2d 4h`).

### 🎨 Design
- Ionity obsidian-glass visual language (`#3366FF → #00D2FF` gradient accents), custom-drawn flicker-free panel, per-monitor DPI aware.
- Bespoke **orb icon pack**: SVG master, PNG 16–1024 px, multi-resolution `.ico`; Linux hicolor icon theme with scalable SVG + symbolic monochrome icon; freedesktop `.desktop` launcher.
- Official Ionity node mark sourced from `index.ionity.co.za`.
- Clean landing site (TaxPilot-style minimal gate hero with antigravity particle field, Roboto typography, section grids) at <https://key-view.ionity.co.za>.

### 🌍 Platforms & installers
| Platform | Package | Notes |
|---|---|---|
| Windows 10 (build 19041+) / 11 x64 | `Key-View-v1.3.0-win-x64.zip` | Portable, self-contained single `.exe` — no installer, no admin, no .NET install needed |
| Linux x64 (Debian/Ubuntu) | `keyview_1.3.0_amd64.deb` | Installs `/opt/keyview`, `/usr/bin/keyview`, `/usr/share/applications/keyview.desktop`, `/usr/share/icons/hicolor/...` |
| Linux x64 (any distro) | `Key-View-v1.3.0-linux-x64.tar.gz` | Portable self-contained binary + `install.sh` (`--user` / `--system` / `--uninstall`) + icon pack + `.desktop` |

---

## 4. Privacy & security

- **100% local scan** — no external network calls, no telemetry, no analytics, no auto-update pings, no accounts.
- **Values are never shown, stored, logged or transmitted** — only name, scope, length and an 8-character SHA-256 fingerprint.
- **No CLI commands are executed** to detect connectors; no traffic is sent to localhost services.
- **Certificate metadata only** — private keys are never exported; PFX containers are never unlocked.
- **One small state file** written by the app: `%LOCALAPPDATA%\KeyView\state.json` (orb position) plus the activity ledger/log.
- **Open source (MIT)** — every line auditable, reproducible smoke tests, Open Source Certificate sealed in the repo and About card.
- Runs as a standard user (`asInvoker`, no UAC prompt).

---

## 5. Who it's for

- **Developers** — see which API keys are live in your environment before a build leaks one; know the exact registry hive each one lives in.
- **AI builders** — one orb for OpenAI, Anthropic, Gemini, DeepSeek, Groq and every other provider key on the machine, with an AI count always visible.
- **Ops & DevOps** — check at a glance which cloud CLIs are signed in (GitHub, Google Cloud, Azure, AWS, Firebase, Vercel, Netlify, Wrangler, Supabase, kubectl, Terraform) and which local services are listening/exposed.
- **Security-minded teams** — verify a workstation without ever exposing a secret: offline evidence, masked values, fingerprints instead of keys.
- **Reviewers & auditors** — public MIT source, sealed certificate, reproducible smoke tests.

---

## 6. Technical specifications

| Item | Value |
|---|---|
| Runtime | .NET 10 (self-contained — nothing to install) |
| Windows UI | WinForms custom-painted (OrbForm, PanelForm, AboutForm) |
| Linux UI | Avalonia 11.3 (OrbWindow, PanelWindow, AboutWindow) |
| Core library | `KeyView.Core` (net10.0) shared by both UIs and tests |
| Tests | 67 xUnit tests — smart shape detection, env scopes, SSH, certificates, .env files, localhost classification, activity-log lifecycle/uptime, secret-leak guards |
| CLI switches | `--version`, `--scan` (metadata-only JSON), `--preview <dir>` (5 PNG renders) |
| Scan time | ~0.3–2.5 s depending on folder depth (runs in background every 30 s) |
| State | `%LOCALAPPDATA%\KeyView\` on Windows, `~/.local/share/KeyView/` on Linux |
| License | MIT |
| Version | 1.3.0 — "Shadow AI & Posture" |

---

## 7. Download & links

- **Windows:** [Key-View-v1.3.0-win-x64.zip](https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/download/v1.3.0/Key-View-v1.3.0-win-x64.zip)
- **Linux `.deb`:** [keyview_1.3.0_amd64.deb](https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/download/v1.3.0/keyview_1.3.0_amd64.deb)
- **Linux `.tar.gz`:** [Key-View-v1.3.0-linux-x64.tar.gz](https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/download/v1.3.0/Key-View-v1.3.0-linux-x64.tar.gz)
- **Checksums:** `SHA256SUMS.txt`, `SHA256SUMS-linux.txt`
- **Website:** <https://key-view.ionity.co.za> · alias <https://key-scan.ionity.co.za>
- **Product page:** <https://ionity.co.za/software/#keyview>
- **Source:** <https://github.com/Ionity-Global-Pty-Ltd/Key-View>
- **Licence:** [LICENSE](../LICENSE) · [Open Source Certificate](../OPEN-SOURCE-CERTIFICATE.md) · [sealed SVG](open-source-certificate.svg)
- **POC:** [docs/POC.md](POC.md) · runner in [`poc/`](../poc/)

---

## 8. Release history

| Version | Codename | Highlights |
|---|---|---|
| 1.3.0 | Shadow AI & Posture | Persistent activity log (status/description/uptime), localhost services + network availability, cache-busted site & new product banner |
| 1.1.0 | Smart Detection | Value-shape detection, SSH keys, certificates, .env files, dropdown filter, throw-and-bounce orb, Linux Avalonia app + `.deb`/`tar.gz` installer, hicolor icon pack + `.desktop` |
| 1.0.0 | First Smoke Test | Floating KEYS orb, active env key scanner, 18 CLI connectors, MIT + Open Source Certificate, static site |

---

## 9. Licence & marks

Key-View source code is released under the **MIT License** (see `LICENSE`). The **Key-View**, **Ionity Global**, **Ionity** and **AEDi** names and logos are marks of Ionity Global (Pty) Ltd; official Ionity brand assets from `index.ionity.co.za` remain the property of Ionity Global (Pty) Ltd.

*© 2018–2026 Antwerp Designs | Ionity Global (Pty) Ltd — Johan Wilhelm van Antwerp.*
