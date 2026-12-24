# Key-View by Ionity Global - POC runner (Windows PowerShell 5.1+, ASCII only).
# Runs unit tests, performs a real metadata-only scan, renders the 5 preview images and prints PASS/FAIL checks.
# Usage:
#   powershell -ExecutionPolicy Bypass -File .\poc\run-poc.ps1 [-SkipTests]

param([switch]$SkipTests)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..").Path
Set-Location $root
$outDir = Join-Path $PSScriptRoot 'out'
if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function Invoke-Captured {
    param([string]$File, [string]$Arguments, [int]$TimeoutMs = 40000)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $File
    $psi.Arguments = $Arguments
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $proc = [System.Diagnostics.Process]::Start($psi)
    $stdoutTask = $proc.StandardOutput.ReadToEndAsync()
    $stderrTask = $proc.StandardError.ReadToEndAsync()
    if (-not $proc.WaitForExit($TimeoutMs)) {
        try { $proc.Kill() } catch {}
        throw "Timed out: $File $Arguments"
    }
    return [pscustomobject]@{ ExitCode = $proc.ExitCode; StdOut = $stdoutTask.Result; StdErr = $stderrTask.Result }
}

$results = New-Object System.Collections.ArrayList
function Check([string]$Name, [bool]$Ok, [string]$Detail) {
    [void]$results.Add([pscustomobject]@{ Check = $Name; Pass = $Ok; Detail = $Detail })
    $tag = if ($Ok) { 'PASS' } else { 'FAIL' }
    $color = if ($Ok) { 'Green' } else { 'Red' }
    Write-Host ("  [{0}] {1} - {2}" -f $tag, $Name, $Detail) -ForegroundColor $color
}

Write-Host ""
Write-Host "==============================================================" -ForegroundColor Cyan
Write-Host "  Key-View by Ionity Global - Proof of Concept runner" -ForegroundColor Cyan
Write-Host "==============================================================" -ForegroundColor Cyan
Write-Host ""

# ---------------------------------------------------------------- 1) Tests
Write-Host "STEP 1 - Unit tests" -ForegroundColor White
if ($SkipTests) {
    Write-Host "  skipped (-SkipTests)" -ForegroundColor DarkGray
} else {
    $testOut = & dotnet test Key-View.slnx -c Release --nologo 2>&1 | Out-String
    $m = [regex]::Match($testOut, 'Passed!\s*-\s*Failed:\s*(\d+),\s*Passed:\s*(\d+)')
    $ok = ($LASTEXITCODE -eq 0) -and $m.Success -and ($m.Groups[1].Value -eq '0')
    $detail = if ($m.Success) { "$($m.Groups[2].Value) passed, $($m.Groups[1].Value) failed" } else { "exit code $LASTEXITCODE" }
    Check "Unit tests" $ok $detail
}

# ---------------------------------------------------------------- 2) Build app if needed
$exe = Join-Path $root "src\KeyView.App\bin\Release\net10.0-windows\KeyView.App.exe"
if (-not (Test-Path $exe)) {
    Write-Host "Building Windows app..." -ForegroundColor DarkGray
    dotnet build src\KeyView.App\KeyView.App.csproj -c Release --nologo | Out-Null
}
if (-not (Test-Path $exe)) { throw "KeyView.App.exe not found - build failed." }

# ---------------------------------------------------------------- 3) Headless scan
Write-Host ""
Write-Host "STEP 2 - Smart scan (--scan, metadata only)" -ForegroundColor White
$scan = Invoke-Captured -File $exe -Arguments "--scan"
Check "Scan exit code 0" ($scan.ExitCode -eq 0) ("exit " + $scan.ExitCode)
$noValueField = -not ($scan.StdOut -match '"value"\s*:')
Check "No secret value field in JSON" $noValueField "metadata only"
$report = $scan.StdOut | ConvertFrom-Json
foreach ($section in @('keys', 'sshKeys', 'certificates', 'environmentFiles', 'services', 'connectors', 'activityLog', 'aiTools', 'posture')) {
    $prop = $report.PSObject.Properties[$section]
    Check ("JSON section '" + $section + "'") ($null -ne $prop -and $null -ne $prop.Value) ("items: " + @($prop.Value).Count)
}
if ($null -ne $report.totalCredentialCount) {
    $sum = [int]$report.activeKeyCount + [int]$report.sshKeyCount + [int]$report.certificateCount + [int]$report.environmentFileCount
    Check "Total credential count" ($sum -eq [int]$report.totalCredentialCount) ("$sum = $($report.totalCredentialCount)")
    Write-Host ("  Counts: env keys={0} (AI {1}) | SSH={2} | certs={3} | env files={4} | localhost services={5} | CLI active={6}/{7} | net={8}" -f `
        $report.activeKeyCount, $report.aiKeyCount, $report.sshKeyCount, $report.certificateCount, $report.environmentFileCount, `
        @($report.services).Count, $report.activeConnectorCount, $report.installedConnectorCount, $report.networkAvailable) -ForegroundColor DarkGray
}

# ---------------------------------------------------------------- 4) Preview renders
Write-Host ""
Write-Host "STEP 3 - Preview renders (--preview)" -ForegroundColor White
$prev = Invoke-Captured -File $exe -Arguments ("--preview `"" + $outDir + "`"") -TimeoutMs 40000
Check "Preview exit code 0" ($prev.ExitCode -eq 0) ("exit " + $prev.ExitCode)
foreach ($img in @('orb.png', 'panel-keys.png', 'panel-detail.png', 'panel-filter.png', 'panel-ai.png', 'about.png')) {
    $p = Join-Path $outDir $img
    $exists = (Test-Path $p) -and ((Get-Item $p).Length -gt 5000)
    $size = if (Test-Path $p) { (Get-Item $p).Length } else { 0 }
    Check ("Preview " + $img) $exists ("${size} bytes")
}

# ---------------------------------------------------------------- 5) Sanitised summary
$summary = [ordered]@{
    generatedAt = (Get-Date).ToString('o')
    version = '1.2.0'
    counts = [ordered]@{
        envKeys = [int]$report.activeKeyCount
        aiKeys = [int]$report.aiKeyCount
        sshKeys = [int]$report.sshKeyCount
        certificates = [int]$report.certificateCount
        environmentFiles = [int]$report.environmentFileCount
        localhostServices = @($report.services).Count
        cliActive = [int]$report.activeConnectorCount
        cliInstalled = [int]$report.installedConnectorCount
        networkAvailable = [bool]$report.networkAvailable
    }
    checks = $results
}
$summary | ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $outDir 'poc-report.json') -Encoding utf8

$failed = @($results | Where-Object { -not $_.Pass }).Count
Write-Host ""
Write-Host "==============================================================" -ForegroundColor Cyan
if ($failed -eq 0) {
    Write-Host ("  POC PASSED - {0}/{1} checks" -f $results.Count, $results.Count) -ForegroundColor Green
} else {
    Write-Host ("  POC FAILED - {0} of {1} checks failed" -f $failed, $results.Count) -ForegroundColor Red
}
Write-Host ("  Report + previews: {0}" -f $outDir) -ForegroundColor DarkGray
Write-Host "==============================================================" -ForegroundColor Cyan
if ($failed -gt 0) { exit 1 }
