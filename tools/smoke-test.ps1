# Key-View by Ionity Global - smoke test (ASCII only for Windows PowerShell 5.1).
# Usage: .\tools\smoke-test.ps1 [-Live] [-SkipTests]
param(
    [switch]$Live,
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot\..").Path
Set-Location $root

function Invoke-Captured {
    param([string]$File, [string]$Arguments, [int]$TimeoutMs = 20000)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $File
    $psi.Arguments = $Arguments
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $proc = [System.Diagnostics.Process]::Start($psi)
    $stdout = $proc.StandardOutput.ReadToEnd()
    $stderr = $proc.StandardError.ReadToEnd()
    if (-not $proc.WaitForExit($TimeoutMs)) {
        try { $proc.Kill() } catch {}
        throw "Timed out: $File $Arguments"
    }
    return [pscustomobject]@{ ExitCode = $proc.ExitCode; StdOut = $stdout; StdErr = $stderr }
}

Write-Host "== Key-View smoke test =="

if (-not $SkipTests) {
    Write-Host "[1/4] Unit tests..."
    dotnet test Key-View.slnx -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed" }
}

$exe = Join-Path $root "src\KeyView.App\bin\Release\net10.0-windows\KeyView.App.exe"
if (-not (Test-Path $exe)) {
    Write-Host "Building app..."
    dotnet build src\KeyView.App\KeyView.App.csproj -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw "Build failed" }
}

Write-Host "[2/4] Headless scan (--scan)..."
$scan = Invoke-Captured -File $exe -Arguments "--scan"
if ($scan.ExitCode -ne 0) { throw "scan exited $($scan.ExitCode): $($scan.StdErr)" }
if ($scan.StdOut -match '"value"\s*:') { throw "SECURITY: a 'value' field leaked into scan JSON" }
$report = $scan.StdOut | ConvertFrom-Json
if ($null -eq $report.keys) { throw "scan JSON missing keys" }
if ($null -eq $report.connectors) { throw "scan JSON missing connectors" }
foreach ($sec in @("sshKeys", "certificates", "environmentFiles", "services", "aiTools", "posture", "activityLog")) { if ($null -eq $report.$sec) { throw "scan JSON missing $sec" } }
foreach ($k in $report.keys) {
    if ($k.fingerprint.Length -ne 8) { throw "Bad fingerprint length for $($k.name)" }
}
Write-Host ("      Keys: {0} (AI: {1}) | CLI active: {2} of {3}" -f $report.activeKeyCount, $report.aiKeyCount, $report.activeConnectorCount, $report.installedConnectorCount)

Write-Host "[3/4] Offline preview render (--preview)..."
$preview = Join-Path $env:TEMP "keyview-smoke-preview"
if (Test-Path $preview) { Remove-Item -Recurse -Force $preview }
$prev = Invoke-Captured -File $exe -Arguments "--preview `"$preview`"" -TimeoutMs 30000
if ($prev.ExitCode -ne 0) { throw "preview exited $($prev.ExitCode): $($prev.StdErr)" }
foreach ($f in @("orb.png", "panel-keys.png", "panel-detail.png", "panel-filter.png", "panel-ai.png", "about.png")) {
    $path = Join-Path $preview $f
    if (-not (Test-Path $path)) { throw "Missing preview render: $f" }
    if ((Get-Item $path).Length -lt 5000) { throw "Preview render too small: $f" }
}
Write-Host "      Rendered 6 preview images to $preview"

if ($Live) {
    Write-Host "[4/4] Live launch check..."
    $app = Start-Process -FilePath $exe -PassThru
    Start-Sleep -Seconds 3
    $app.Refresh()
    if ($app.HasExited) { throw "App exited early with code $($app.ExitCode)" }
    if (-not $app.Responding) { throw "App window is not responding" }
    Write-Host ("      Alive, responding, {0} MB working set" -f [math]::Round($app.WorkingSet64 / 1MB, 1))
    Stop-Process -Id $app.Id -Force
} else {
    Write-Host "[4/4] Live launch check skipped (pass -Live to enable)."
}

Write-Host ""
Write-Host "SMOKE TEST PASSED"
