# Key-View by Ionity Global — Proof of Concept (POC)

**Version:** 1.3.0 "Shadow AI & Posture"  
**Live site:** <https://key-view.ionity.co.za> (alias: <https://key-scan.ionity.co.za>)  
**Repository:** <https://github.com/Ionity-Global-Pty-Ltd/Key-View>  
**Release:** <https://github.com/Ionity-Global-Pty-Ltd/Key-View/releases/tag/v1.3.0>  
**License:** MIT · Open Source Certificate `IONITY-OSS-KV-2026-001`

---

## 1. What this POC proves

| # | Hypothesis | Proven by |
|---|---|---|
| 1 | A single small desktop utility can show **every active credential on a machine** (API/AI keys, SSH keys, certificates, `.env` files) without ever exposing a secret value. | `KeyView.Core` scanners return metadata only (name, scope, length, fingerprint); 67 unit tests include leak guards asserting serialized output never contains fixture secrets. |
| 2 | **Smart detection** can recognise secrets by *value shape*, not just variable names. | `SmartSecretDetector` recognises OpenAI/Anthropic/Stripe/GitHub/GitLab/Slack/Discord/AWS/Google/Twilio/Groq/HF/Replicate/npm/SendGrid/PyPI/DigitalOcean/Shopify/Square/age tokens, JWTs, PEM blocks, webhooks and credentialed connection strings. |
| 3 | A **floating KEYS orb** can stay on top of the desktop, be dragged and **thrown so it bounces**, and open a clean panel on click. | `OrbForm` (WinForms) and `OrbControl` (Avalonia) implement throw velocity, drag, edge bounce (restitution 0.74) and position persistence in `%LOCALAPPDATA%\KeyView\state.json`. |
| 4 | CLI connectors can be detected **offline** (no commands executed, no network). | `CliScanner` checks executable presence on `PATH` and reads local session/config evidence for 18 tools (GitHub CLI, Git, Firebase, gcloud, Azure, AWS, Docker, npm, OpenCode, Claude Code, Ollama, kubectl, Terraform, Vercel, Netlify, Wrangler, Supabase, Stripe). |
| 5 | Localhost services and network state can be shown **with or without internet access**. | `LocalServiceScanner` reads the OS listening-socket table (no traffic sent), classifies 30+ ports and flags Loopback vs Exposed; hero status shows `net online/offline`. |
| 6 | Every sensed item can be tracked in a **persistent activity log** with status, description and uptime. | `ActivityLogService` writes `activity-state.json` + `activity-log.jsonl` under `%LOCALAPPDATA%\KeyView` and emits `DETECTED · CONNECTED · OPENED · CHANGED · DISCONNECTED · CLOSED · REMOVED · ONLINE · OFFLINE`. |
| 7 | One codebase can ship **Windows and Linux** builds with proper installers, icon pack and `.desktop` entry. | Windows self-contained zip + Linux `Key-View-v1.3.0-linux-x64.tar.gz` (with `install.sh`/`uninstall.sh`) + `keyview_1.3.0_amd64.deb`; CI builds & smoke-tests both on `windows-latest` and `ubuntu-latest`. |
| 8 | The whole thing can be **open source, auditable and publicly released**. | MIT licence, public repo, sealed Open Source Certificate, GitHub release with checksums, CI green. |

---

## 2. What it does (capability summary)

- **Floating KEYS orb** — shows active credential count and AI key count; always on top; click → panel; right-click → Open / Rescan / About / Exit; tray icon; remembers position; **throw it and it bounces**.
- **Smart credential detection** across Windows **User** (`HKCU\Environment`), **Machine** and **Session** scopes, plus:
  - **SSH keys** in `~/.ssh` (algorithm, private/public, encryption state from the header only, OpenSSH `SHA256:` fingerprint, comment).
  - **Certificates** from the Windows `CurrentUser\My` store and local `.crt/.cer/.pem/.der/.pfx/.p12` files (issuer, expiry, days left, thumbprint, private-key flag; PFX listed without unlocking).
  - **Environment files** (`.env`, `.env.*`, `*.env`) — variable names and count only.
- **Dropdown filter** — `All types · Environments · AI keys · SSH keys · Certificates · Env files · Localhost services · Cloud · DevOps & tools · Payments · Messaging · Database`, each with live counts.
- **WHERE cards** — click any row for location, scope, value length + fingerprint + detector; or key type/encryption/fingerprint; or issuer/validity/thumbprint; or variable names; or endpoint/bind/scope/service.
- **CLI connectors** — 18 tools, active sessions sorted first, exec + evidence paths, status text.
- **Activity log** — status, description, uptime per sensed item.
- **Network availability** — `net online/offline`; localhost services work either way.
- **Privacy** — offline scan, no CLI execution, no external requests, values never displayed/stored/logged/transmitted.

---

## 3. Evidence (smoke test results)

| Check | Result |
|---|---|
| `dotnet test Key-View.slnx -c Release` | **67 passed, 0 failed** |
| Windows `KeyView.App.exe --scan` | exit 0; JSON has `keys`, `sshKeys`, `certificates`, `environmentFiles`, `services`, `networkAvailable`, `activityLog`, `connectors`; **no `value` field** |
| Windows `KeyView.App.exe --preview <dir>` | renders 5 PNGs: `orb.png`, `panel-keys.png`, `panel-detail.png`, `panel-filter.png`, `about.png` |
| Windows live launch | alive, responding (~66 MB working set) |
| Linux `keyview --version` / `--scan` | verified in CI on `ubuntu-latest` |
| Linux `.deb` | `dpkg-deb --info` / `--contents` verified in CI |
| Live site | `https://key-view.ionity.co.za` → 200 OK (Cloudflare Worker `keyview-edge` → GitHub Pages) |
| Live product card | `https://ionity.co.za/software/#keyview` → Key-View 1.3.0 "Shadow AI & Posture" |
| Sample scan on the build machine | 1 active env key, 2 SSH keys, 5 certificates, 0 .env files, several localhost services, 8/12 CLI connectors active |

---

## 4. 5-minute demo script

1. **Open the live site:** <https://key-view.ionity.co.za> — show the floating orb hero, features, dropdown filter preview and downloads.
2. **Run the app (Windows):** unzip `Key-View-v1.3.0-win-x64.zip`, run `KeyView.App.exe`.
   - Orb appears bottom-right showing the active count + AI count.
   - **Drag it slowly → moves.** **Flick it → it flies and bounces off the desktop edges, then settles.**
   - **Click the orb** → panel opens: hero totals, `KEYS & CREDENTIALS` list with chips, `CLI CONNECTORS`, `ACTIVITY LOG`.
3. **Click the dropdown** (`All types ▾`) → choose *SSH keys*, *Certificates*, *Env files*, *Localhost services*, *AI keys* … counts update.
4. **Click any row** → WHERE card expands (location / fingerprint / issuer / endpoint; never a secret value).
5. **Click a CLI connector** → executable, evidence path, status text, detail note.
6. **Scroll to ACTIVITY LOG** → see `CONNECTED · GitHub CLI`, `DETECTED · …`, `OPENED · localhost:…`, `NET · ONLINE` with descriptions and uptime chips.
7. **Linux:** `sudo apt install ./keyview_1.3.0_amd64.deb` → launch **Key-View** from the menu (icon + `.desktop` entry installed via the hicolor icon pack).
8. **Prove privacy:** `KeyView.App.exe --scan | Select-String '"value"'` → no matches.

---

## 5. POC runner

```powershell
# From the repository root (Windows)
powershell -ExecutionPolicy Bypass -File .\poc\run-poc.ps1
```

The script runs unit tests, performs a real `--scan` (sanitised summary, no values), renders the 5 preview images into `poc\out\`, and prints PASS/FAIL for each POC check. A sanitised sample of the scan output lives in `poc\sample-output.json`.

---

## 6. Architecture (POC scope)

```
KeyView.Core (net10.0)
 ├─ KeyClassifier / SmartSecretDetector     name + value-shape classification
 ├─ EnvironmentKeyScanner                   User / Machine / Session scopes → metadata only
 ├─ SshKeyScanner                           ~/.ssh → algorithm, encryption, OpenSSH fingerprint
 ├─ CertificateScanner                      Windows store + cert files → subject/issuer/expiry
 ├─ EnvironmentFileScanner                  .env files → names + count only
 ├─ LocalServiceScanner                     OS listening sockets → 30+ port map, Loopback/Exposed
 ├─ CliScanner                              18 offline probes (PATH + local evidence)
 ├─ ActivityLogService                      persistent ledger + JSONL events + uptime
 └─ KeyViewScanner                          ScanReport { keys, sshKeys, certificates, environmentFiles,
                                                         services, networkAvailable, activityLog, connectors }

KeyView.App (WinForms, net10.0-windows)      OrbForm · PanelForm · AboutForm · TrayAppContext · PreviewRenderer
KeyView.App.Avalonia (net10.0, Linux)        OrbWindow · PanelWindow · AboutWindow · DesktopController
site/                                        static site → GitHub Pages → Cloudflare Worker keyview-edge
packaging/linux/ + assets/icon-pack/         .desktop, install.sh/uninstall.sh, hicolor 16–1024 + svg + symbolic
```

---

## 7. Known limits of the POC

- Linux build was smoke-tested headlessly in CI (`--version`, `--scan`, `dpkg-deb`) — interactive GUI click-through is validated on Windows; a compositor (transparency) is recommended on Linux desktops for the orb window.
- Certificate support covers `CurrentUser\My` (not machine store / smart cards) and common folders for certificate files.
- High-entropy detection is heuristic: non-secret random strings in env vars may occasionally appear as "High-entropy token" (clearly labelled; harness vars like `OPENCODE_*` are excluded).
- Windows portable build is a zip (no MSI/EXE installer) by design; Linux ships `.deb` + portable `tar.gz`.
- Gemini-generated art was not used: the image model needed a paid balance; custom vector orb art is used consistently instead.

---

## 8. Next steps (post-POC)

- Optional Windows installer (MSIX/Inno) and signed builds (SignPath).
- More certificate stores (LocalMachine\My, Root) with explicit consent.
- Optional localhost HTTP title probe behind an opt-in flag.
- Package-manager distribution (winget / Flathub / AUR).
