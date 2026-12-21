# Key-View by Ionity Global - interactive Cloudflare DNS setup helper (ASCII only, PowerShell 5.1+).
# Prompts for every value (press Enter to accept the default), tests the token, saves it for the CLI,
# and optionally creates the key-scan.ionity.co.za CNAME record.
#
# Run with:
#   powershell -ExecutionPolicy Bypass -File ".\tools\setup-cloudflare-dns.ps1"

$ErrorActionPreference = 'Stop'
$Api = 'https://api.cloudflare.com/client/v4'
$TokenFile = Join-Path $env:APPDATA 'xdg.config\.wrangler\cf-dns-token.txt'
$SavedPath = Join-Path $env:LOCALAPPDATA 'KeyView\cloudflare.json'

function Ask([string]$Prompt, [string]$Default) {
    $suffix = if ($Default) { " [$Default]" } else { '' }
    $answer = Read-Host ("{0}{1}" -f $Prompt, $suffix)
    if ($null -eq $answer) { $answer = '' }
    $answer = $answer.Trim().Trim("'").Trim('"').Trim()
    if ($answer.Length -eq 0) { return $Default }
    return $answer
}

function Invoke-CF {
    param([string]$Method, [string]$Uri, [string]$Token, $Body = $null)
    $headers = @{ Authorization = "Bearer $Token" }
    if ($null -ne $Body) {
        $json = $Body | ConvertTo-Json -Depth 6 -Compress
        return Invoke-RestMethod -Method $Method -Uri $Uri -Headers $headers -Body $json -ContentType 'application/json' -TimeoutSec 30
    }
    return Invoke-RestMethod -Method $Method -Uri $Uri -Headers $headers -TimeoutSec 30
}

Write-Host ""
Write-Host "==============================================================" -ForegroundColor Cyan
Write-Host "  Key-View x Cloudflare DNS setup (interactive)" -ForegroundColor Cyan
Write-Host "==============================================================" -ForegroundColor Cyan

# ---------------------------------------------------------------- 1) Token
$tok = ''
for ($attempt = 1; $attempt -le 5; $attempt++) {
    Write-Host ""
    Write-Host "STEP 1 - Cloudflare API token" -ForegroundColor White
    Write-Host "  Dashboard: https://dash.cloudflare.com/profile/api-tokens" -ForegroundColor DarkGray
    Write-Host "  Create Token -> template 'Edit zone DNS' -> scope: ionity.co.za -> Create Token" -ForegroundColor DarkGray
    $raw = Read-Host "  Paste token (then press Enter)"
    $candidate = if ($null -eq $raw) { '' } else { $raw.Trim().Trim("'").Trim('"').Trim() }
    if ($candidate.Length -lt 20) {
        Write-Host ("  Too short ({0} chars). Copy the whole token value from Cloudflare." -f $candidate.Length) -ForegroundColor Yellow
        continue
    }
    if ($candidate -match '\s') {
        Write-Host "  The token contains spaces - paste only the token string." -ForegroundColor Yellow
        continue
    }
    $tok = $candidate
    break
}
if (-not $tok) { Write-Host "No valid token entered. Nothing changed." -ForegroundColor Red; exit 1 }

# ---------------------------------------------------------------- 2) Values
Write-Host ""
Write-Host "STEP 2 - DNS record values (press Enter to accept each default)" -ForegroundColor White
$Zone = Ask "  Zone name" "ionity.co.za"
$Name = Ask "  Record name (subdomain)" "key-scan"
$Target = Ask "  CNAME target" "ionity-global-pty-ltd.github.io"
$FullName = if ($Name.EndsWith(".$Zone")) { $Name } else { "$Name.$Zone" }
$ProxiedAnswer = Ask "  Proxy through Cloudflare? (y/N - DNS only is recommended for GitHub Pages)" "n"
$Proxied = ($ProxiedAnswer -match '^[yY]')

# ---------------------------------------------------------------- 3) Test
Write-Host ""
Write-Host "STEP 3 - Testing token (read-only)..." -ForegroundColor White
try {
    $verify = Invoke-CF -Method GET -Uri "$Api/user/tokens/verify" -Token $tok
    Write-Host ("  Token verify: {0}" -f $verify.result.status) -ForegroundColor Green
} catch {
    Write-Host ("  Token verify FAILED: {0}" -f $_.Exception.Message) -ForegroundColor Red
    exit 1
}
try {
    $zones = Invoke-CF -Method GET -Uri "$Api/zones?name=$Zone" -Token $tok
    $zone = $zones.result | Where-Object { $_.name -eq $Zone } | Select-Object -First 1
    if (-not $zone) { Write-Host ("  Zone '{0}' not found for this token." -f $Zone) -ForegroundColor Red; exit 1 }
    Write-Host ("  Zone read: OK ({0}, id {1})" -f $zone.name, $zone.id) -ForegroundColor Green
} catch {
    Write-Host ("  Zone read FAILED: {0}" -f $_.Exception.Message) -ForegroundColor Red
    exit 1
}
$ZoneId = $zone.id
try {
    $existing = Invoke-CF -Method GET -Uri "$Api/zones/$ZoneId/dns_records?name=$FullName" -Token $tok
    Write-Host ("  DNS list: OK ({0} existing record(s) for {1})" -f $existing.result.Count, $FullName) -ForegroundColor Green
    foreach ($r in $existing.result) { Write-Host ("    - {0} {1} -> {2} (proxied={3})" -f $r.type, $r.name, $r.content, $r.proxied) -ForegroundColor DarkGray }
} catch {
    Write-Host ("  DNS list FAILED (token needs 'Zone -> DNS -> Edit'): {0}" -f $_.Exception.Message) -ForegroundColor Red
    exit 1
}

# ---------------------------------------------------------------- 4) Save
Write-Host ""
Write-Host "STEP 4 - Saving token for the CLI..." -ForegroundColor White
try {
    [Environment]::SetEnvironmentVariable('CLOUDFLARE_API_TOKEN', $tok, 'User')
    $dir = Split-Path $TokenFile -Parent
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    [IO.File]::WriteAllText($TokenFile, $tok, (New-Object System.Text.ASCIIEncoding))
    New-Item -ItemType Directory -Force -Path (Split-Path $SavedPath -Parent) | Out-Null
    @{ zone = $Zone; name = $FullName; target = $Target; proxied = $Proxied } | ConvertTo-Json | Set-Content -Path $SavedPath -Encoding ascii
    Write-Host ("  Saved CLOUDFLARE_API_TOKEN (User env) - length {0}" -f $tok.Length) -ForegroundColor Green
    Write-Host ("  Saved token file: {0}" -f $TokenFile) -ForegroundColor Green
} catch {
    Write-Host ("  Could not save token: {0}" -f $_.Exception.Message) -ForegroundColor Red
    exit 1
}

# ---------------------------------------------------------------- 5) Optional DNS create
Write-Host ""
Write-Host "STEP 5 - DNS record" -ForegroundColor White
$answer = Read-Host ("  Create/update CNAME {0} -> {1} now? (Y/n)" -f $FullName, $Target)
if ($answer -match '^[nN]') {
    Write-Host "  Skipped DNS write. You can run this script again anytime." -ForegroundColor DarkGray
    Write-Host ""
    Write-Host "DONE - token tested and saved. Record NOT created yet." -ForegroundColor Cyan
    exit 0
}

try {
    $payload = @{ type = 'CNAME'; name = $FullName; content = $Target; proxied = $Proxied; ttl = 1 }
    $current = Invoke-CF -Method GET -Uri "$Api/zones/$ZoneId/dns_records?name=$FullName" -Token $tok
    $cnames = @($current.result | Where-Object { $_.type -eq 'CNAME' })
    if ($cnames.Count -gt 0) {
        $rec = $cnames[0]
        if ($rec.content -eq $Target -and [bool]$rec.proxied -eq $Proxied) {
            Write-Host ("  Already correct: CNAME {0} -> {1} (proxied={2})" -f $rec.name, $rec.content, $rec.proxied) -ForegroundColor Green
        } else {
            $upd = Invoke-CF -Method PUT -Uri "$Api/zones/$ZoneId/dns_records/$($rec.id)" -Token $tok -Body $payload
            Write-Host ("  Updated: CNAME {0} -> {1} (proxied={2})" -f $upd.result.name, $upd.result.content, $upd.result.proxied) -ForegroundColor Green
        }
    } else {
        $new = Invoke-CF -Method POST -Uri "$Api/zones/$ZoneId/dns_records" -Token $tok -Body $payload
        Write-Host ("  Created: CNAME {0} -> {1} (proxied={2})" -f $new.result.name, $new.result.content, $new.result.proxied) -ForegroundColor Green
    }
    Write-Host ""
    Write-Host "DONE - token saved, DNS record set. Tell the assistant 'done'." -ForegroundColor Cyan
} catch {
    Write-Host ("  DNS write FAILED: {0}" -f $_.Exception.Message) -ForegroundColor Red
    exit 1
}
