# Key-View by Ionity Global — v1.2.0 "Signal & Log"

**Released:** 21 December 2026 · **License:** MIT · **Open Source Certificate:** `IONITY-OSS-KV-2026-001`

## What's new in v1.2.0

### 📜 Activity Log (status · description · uptime)
- Persistent log stored locally in `%LOCALAPPDATA%\KeyView\activity-log.jsonl` (ledger in `activity-state.json`).
- Records every sensed item — env keys, SSH keys, certificates, .env files, CLI connectors, localhost services and network state — with **first-seen uptime**, **status** and a **connection description**.
- Events only fire on real change: `DETECTED`, `CONNECTED`, `RECONNECTED`, `DISCONNECTED`, `OPENED`, `CLOSED`, `CHANGED`, `ONLINE`, `OFFLINE`, `REMOVED`.
- Panel section **ACTIVITY LOG** shows the latest events newest-first with kind chips (`ENV · AI · SSH · CERT · ENV FILE · LOCAL · CLI · NET`) and uptime chips (`NOW`, `3h 12m`, `2d 4h`).

### 🌐 Open Localhost / hosted environments
- New **Localhost services** dropdown category listing listening TCP sockets from the OS table (no traffic is sent).
- Recognises Ollama (:11434), Vite (:5173), Node/Next (:3000), Angular (:4200), Flask/ASP.NET (:5000/:5001), Live Server (:5500), Python/Django/Laravel (:8000), proxy/Jenkins (:8080), PostgreSQL (:5432), MySQL (:3306), Redis (:6379), MongoDB (:27017), Elasticsearch (:9200), RabbitMQ (:15672), SSH (:22), RDP (:3389), SMB (:445) and more.
- Chips: **LOCALHOST** (loopback only) vs **EXPOSED** (bound to all interfaces / LAN), **HTTP** vs **TCP**. WHERE card shows endpoint URL, listening addresses, scope and service description.
- **Network status**: hero line shows `net online` / `net offline` — localhost services are listed **with or without network access** (offline note in the WHERE card).

### 🔧 Also in this release
- `ScanReport` JSON now includes `services`, `networkAvailable` and `activityLog` (metadata only — never secrets).
- 62 unit tests (activity-log lifecycle with simulated clocks, uptime, localhost port classification, secret-leak guards).
- Version 1.2.0 across Core, Windows app, Avalonia/Linux app, site, OG banner and `ionity.co.za` product card.

## Release assets

| Asset | Platform |
|---|---|
| `Key-View-v1.2.0-win-x64.zip` | Windows 10/11 x64 portable |
| `Key-View-v1.2.0-linux-x64.tar.gz` | Linux x64 portable + `install.sh` / icon pack / `.desktop` |
| `keyview_1.2.0_amd64.deb` | Debian / Ubuntu amd64 installer |
| `SHA256SUMS.txt`, `SHA256SUMS-linux.txt` | Checksums |
