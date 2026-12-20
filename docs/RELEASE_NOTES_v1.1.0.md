# Key-View by Ionity Global — v1.1.0 "Smart Detection"

**Released:** 21 December 2026 · **License:** MIT · **Open Source Certificate:** `IONITY-OSS-KV-2026-001`

Key-View is a floating **KEYS** orb for Windows and Linux that shows every active API key, AI key,
SSH key, certificate, .env file and CLI connector on your machine — locally, privately, and without
ever displaying a secret value.

## What's new in v1.1.0

### 🧠 Smart detection (way beyond env names)
- **Value-shape detection** — secrets are recognised by what they look like, even when the variable
  name is innocent: OpenAI (`sk-…`, `sk-proj-…`, `sk-svcacct-…`), Anthropic (`sk-ant-…`), Stripe
  (`sk_live_`, `rk_`, `pk_`), GitHub (`ghp_`, `gho_`, `ghu_`, `ghs_`, `ghr_`, `github_pat_`), GitLab
  (`glpat-`), Slack (`xoxb-`, `xoxp-`, `xapp-`, webhook URLs), Discord webhooks, Groq (`gsk_`),
  Hugging Face (`hf_`), Replicate (`r8_`), Google (`AIza…`), AWS (`AKIA…` / `ASIA…`), Twilio SIDs,
  npm tokens, SendGrid (`SG.`), DigitalOcean, Shopify, Square, PyPI, age keys, JWTs (`eyJ…`),
  PEM private-key blocks and credentialed connection strings (`postgres://user:pass@host`).
- **New categories** — `ENV` (environment variables), `DB` (database connection strings), plus the
  existing AI, Cloud, DevOps, Payments and Messaging groups (29 known AI provider names).
- Smart noise filter: harness/session variables (e.g. `OPENCODE_*`, `PWD`, `GH_PAGER`) are ignored.

### 🔐 SSH keys
- Scans `~/.ssh`: private keys (`id_ed25519`, `id_rsa`, `id_ecdsa`, `id_dsa`, `*.pem`, `*.ppk`, …)
  and standalone public keys.
- Shows algorithm, private/public state, **encryption state** (reads only the OpenSSH container
  header cipher name — never the key), OpenSSH **SHA256 fingerprint**, comment and path.
- Private key material is never stored on a finding, logged or displayed.

### 📜 Certificates
- **Windows certificate store** (CurrentUser\My) and local certificate files (`*.crt`, `*.cer`,
  `*.pem`, `*.der`, `*.pfx`, `*.p12`) in Documents, Desktop, Downloads and common cert folders.
- Shows subject, issuer, validity dates, days remaining, expired state, thumbprint and whether a
  private key is present. PFX/P12 containers are listed **without ever being unlocked**.
- Duplicate certificates (file + store with the same thumbprint) are de-duplicated.

### 📄 Environment files
- Finds `.env`, `.env.*` and `*.env` files in common project locations (home, Documents, Desktop,
  Downloads; skips `node_modules`, `.git`, `bin`, `obj`, virtualenvs and template files).
- Records **variable names and count only** — values are never stored or shown.

### 🗂 Dropdown filter (categorize everything)
- The **KEYS & CREDENTIALS** header now has a dropdown: **All types · Environments · AI keys ·
  SSH keys · Certificates · Env files · Cloud · DevOps & tools · Payments · Messaging · Database**,
  each with a live count badge. Rows show category/scope chips (`AI`, `ENV`, `SSH`, `PRIVATE`,
  `CERT`, `VALID`, `ENV FILE`, `N VARS`, …).
- Click any row for a **WHERE** card: location, scope, length + fingerprint + detector — or key
  type, encryption state and comment — or issuer, validity and thumbprint — or variable names.

### 🪀 Throwable bouncing orb
- **Grab the KEYS orb and throw it.** It flies with your release velocity, bounces off the desktop
  edges with restitution and air drag, then settles where it stops (and remembers that position).
  Click still opens the panel; dragging still moves it slowly when you don't flick it.

### 🐧 Linux build + installer
- New cross-platform Avalonia UI (`src/KeyView.App.Avalonia`) sharing the same scanner core.
- **Portable `Key-View-v1.1.0-linux-x64.tar.gz`** with `install.sh` / `uninstall.sh`,
  `--user` per-user install support, and auto-start menu entry.
- **Debian/Ubuntu package `keyview_1.1.0_amd64.deb`** (xdg desktop entry, launcher in
  `/usr/bin/keyview`, app in `/opt/keyview`).
- **Icon pack** — full hicolor theme: 16, 24, 32, 48, 64, 128, 256, 512, 1024 px PNGs, a scalable
  SVG and a symbolic monochrome icon. `.desktop` launcher registers categories, keywords and icons.
- Windows build stays a self-contained portable zip (single `KeyView.App.exe`, no install needed).

### 🧹 Polish
- Cleaner panel header, consistent wording, refreshed preview renders (orb, list, detail, dropdown,
  about) and updated website at `key-scan.ionity.co.za`.
- **59 unit tests** (was 42): smart value detection, SSH scanner, certificate scanner, env-file
  scanner, cross-platform CLI paths, secret-leak guards.

## Smoke test results

| Check | Result |
|---|---|
| `dotnet test Key-View.slnx -c Release` | **59 passed, 0 failed** |
| Windows `KeyView.App.exe --scan` | exit 0, JSON includes `keys`, `sshKeys`, `certificates`, `environmentFiles`, `connectors`; no `value` field |
| Windows `KeyView.App.exe --preview <dir>` | renders 5 PNGs (orb, panel-keys, panel-detail, panel-filter, about) |
| Linux `keyview --version` / `--scan` | verified on ubuntu-latest in CI |
| Linux packages | `.deb` control/data verified with `dpkg-deb --info / --contents` in CI |

## Release assets

| Asset | Platform |
|---|---|
| `Key-View-v1.1.0-win-x64.zip` | Windows 10/11 x64 portable |
| `Key-View-v1.1.0-linux-x64.tar.gz` | Linux x64 portable + `install.sh` / icon pack / `.desktop` |
| `keyview_1.1.0_amd64.deb` | Debian / Ubuntu amd64 installer |
| `SHA256SUMS.txt`, `SHA256SUMS-linux.txt` | Checksums |
| `OPEN-SOURCE-CERTIFICATE.md`, `Key-View-Open-Source-Certificate.svg`, `LICENSE` | Open-source certificate & MIT licence |
