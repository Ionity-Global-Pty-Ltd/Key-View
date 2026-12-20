# Key-View by Ionity Global — v1.0.0 "First Smoke Test"

**Released:** 21 December 2026 · **License:** MIT · **Open Source Certificate:** `IONITY-OSS-KV-2026-001`

This is the first public release of Key-View — a floating **KEYS** orb for Windows that shows active
API / AI keys and CLI connectors on your machine, locally and privately.

## Highlights

- 🔵 **Floating KEYS orb** — always-on-top, draggable, animated orbital ring; shows active key count
  and AI key count; hover tooltip; right-click menu (Open · Rescan now · About · Exit); remembers position.
- 🪟 **Key-View panel** — hero gauge with totals, **ACTIVE KEYS** list with category and scope chips,
  **CLI CONNECTORS** list with active-first ordering, scrollable, refresh + close buttons.
- 📍 **Click → see where** — key rows expand a WHERE card (location, scope, masked value length,
  fingerprint, provider); CLI rows expand a WHERE card (executable, evidence path, status, detail).
- 🧠 **AI key recognition** for 29 provider variable names plus generic API key / token / secret patterns.
- 🧩 **18 CLI connectors probed offline**: GitHub CLI, Git, Firebase CLI, Google Cloud SDK, Azure CLI,
  AWS CLI, Docker, npm, OpenCode, Claude Code, Ollama, kubectl, Terraform, Vercel, Netlify,
  Wrangler (Cloudflare), Supabase, Stripe CLI.
- 🔒 **Privacy first** — offline only; no commands executed; no network; secret values never displayed,
  stored or transmitted.
- 🎨 **Ionity obsidian-glass design** — custom orb icons (16–1024 px + multi-size `.ico`), official
  Ionity node mark from index.ionity.co.za, per-monitor DPI aware.
- 🪟 **Tray icon** with menu; single-instance guard; lightweight state in `%LOCALAPPDATA%\KeyView`.
- 📄 **Open source** — MIT License, Open Source Certificate (markdown + sealed SVG), public repo.

## Smoke test results

| Check | Result |
|---|---|
| `dotnet test Key-View.slnx -c Release` | **42 passed, 0 failed** |
| `KeyView.App.exe --scan` | exits 0, valid metadata-only JSON report |
| `KeyView.App.exe --preview <dir>` | renders `orb.png`, `panel-keys.png`, `panel-detail.png`, `about.png` |
| Live launch (4 s) | process alive, responding, ~62 MB working set |
| Secret leakage guard | serialized findings/connectors contain no fixture secret values |

## Release assets

- `Key-View-v1.0.0-win-x64.zip` — portable self-contained Windows x64 build (+ LICENSE, README, certificate)
- `SHA256SUMS.txt`

## Requirements

Windows 10 build 19041 (2004) or later / Windows 11, 64-bit. No installer, no admin rights, no .NET runtime install required.
