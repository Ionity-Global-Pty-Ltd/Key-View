# POC — Key-View by Ionity Global

Proof-of-concept runner and evidence for **Key-View v1.2.0 "Signal & Log"**.

- **Full POC document:** [`../docs/POC.md`](../docs/POC.md)
- **Product description:** [`../docs/PRODUCT-DESCRIPTION.md`](../docs/PRODUCT-DESCRIPTION.md)
- **Sanitised sample scan output:** [`sample-output.json`](sample-output.json)

## Run the POC

```powershell
powershell -ExecutionPolicy Bypass -File .\poc\run-poc.ps1
```

The runner:

1. Runs the 62 unit tests (`dotnet test Key-View.slnx -c Release`).
2. Runs a real metadata-only scan (`KeyView.App.exe --scan`) and checks:
   - exit code 0 and **no `value` field** in the JSON
   - every section present: `keys`, `sshKeys`, `certificates`, `environmentFiles`, `services`, `connectors`, `activityLog`
   - `totalCredentialCount` equals env keys + SSH keys + certificates + env files
3. Renders the 5 preview images with `--preview poc\out` (`orb.png`, `panel-keys.png`, `panel-detail.png`, `panel-filter.png`, `about.png`).
4. Writes `poc\out\poc-report.json` (counts + PASS/FAIL checks, no personal data) and exits non-zero if any check fails.

## Manual checks

```powershell
# Version
.\src\KeyView.App\bin\Release\net10.0-windows\KeyView.App.exe --version

# Scan JSON (no secrets) - look for "value" and you should find nothing
.\src\KeyView.App\bin\Release\net10.0-windows\KeyView.App.exe --scan | Select-String '"value"'

# Render previews
.\src\KeyView.App\bin\Release\net10.0-windows\KeyView.App.exe --preview .\poc\out

# Live sites
#   https://key-view.ionity.co.za   (alias https://key-scan.ionity.co.za)
#   https://ionity.co.za/software/#keyview
```

## What the POC demonstrates

| Area | Demonstrated behaviour |
|---|---|
| Smart detection | Recognises secrets by value shape (`sk-proj-…`, `ghp_…`, `AIza…`, JWTs, `postgres://user:pass@host`, webhooks, PEM blocks) even when the variable name is innocent. |
| SSH keys | Reads `~/.ssh`, reports algorithm, encryption state (header only), OpenSSH `SHA256:` fingerprint and comment. |
| Certificates | Windows `CurrentUser\My` store + local files; subject, issuer, expiry, days left, thumbprint; PFX never unlocked. |
| Environments | User / Machine / Session env scopes plus `.env` files (variable names + count only). |
| Localhost & network | Listening TCP services with Loopback vs Exposed chips, descriptions and `net online/offline` status — works with or without internet. |
| Activity log | Persistent events (`DETECTED · CONNECTED · OPENED · CHANGED · DISCONNECTED · CLOSED · REMOVED · ONLINE · OFFLINE`) with description and uptime. |
| Orb UX | Always-on-top orb, click for panel, drag, **throw → bounce** with edge restitution and drag, remembers position. |
| Privacy | No `value` field anywhere; no CLI execution; no external network requests; 62 tests include secret-leak guards. |
| Open source | MIT licence, Open Source Certificate, public repo, CI-built Windows + Linux packages. |
