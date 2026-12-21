# Key-View by Ionity Global - portable release builder (ASCII only for Windows PowerShell 5.1).
# Usage: .\tools\publish.ps1 [-Version 1.0.0] [-Runtime win-x64]
param(
    [string]$Version = "1.2.0",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot\..").Path
Set-Location $root

$out = Join-Path $root "dist\Key-View"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force -Path $out | Out-Null

Write-Host "[1/3] Publishing self-contained single-file app ($Runtime)..."
dotnet publish src\KeyView.App\KeyView.App.csproj -c Release -r $Runtime --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -o $out
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

Write-Host "[2/3] Adding license, certificate and readme..."
Copy-Item LICENSE, OPEN-SOURCE-CERTIFICATE.md, README.md -Destination $out -Force

Write-Host "[3/3] Packing zip + SHA-256..."
$zip = Join-Path $root "dist\Key-View-v$Version-$Runtime.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path "$out\*" -DestinationPath $zip
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
$sums = Join-Path $root "dist\SHA256SUMS.txt"
"$hash  $(Split-Path $zip -Leaf)" | Set-Content -Path $sums -Encoding ascii

$sizeMB = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host ""
Write-Host "  Built:  $zip ($sizeMB MB)"
Write-Host "  SHA256: $hash"
Write-Host "  Sums:   $sums"
