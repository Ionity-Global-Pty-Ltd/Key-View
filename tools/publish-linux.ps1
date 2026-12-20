# Key-View by Ionity Global - Linux release builder (portable tar.gz + .deb + icon pack + .desktop).
# Runs from Windows (uses tar.exe + writes the .deb ar archive directly) or from Linux with pwsh.
# ASCII only so Windows PowerShell 5.1 parses it cleanly.
param(
    [string]$Version = "1.1.0",
    [string]$Runtime = "linux-x64",
    [string]$DebArch = "amd64"
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot\..").Path
Set-Location $root
$out = Join-Path $root "dist\linux"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force -Path $out | Out-Null

function Write-Lf([string]$src, [string]$dst) {
    $text = [System.IO.File]::ReadAllText($src) -replace "`r`n", "`n"
    [System.IO.File]::WriteAllText($dst, $text, (New-Object System.Text.ASCIIEncoding))
}

function New-TarGz([string]$tarPath, [string]$sourceDir) {
    $tar = Get-Command tar.exe -ErrorAction SilentlyContinue
    if (-not $tar) { $tar = Get-Command tar -ErrorAction SilentlyContinue }
    if (-not $tar) { throw "tar executable not found (needed to build archives)" }
    if (Test-Path $tarPath) { Remove-Item -Force $tarPath }
    & $tar.Source -czf $tarPath -C $sourceDir .
    if ($LASTEXITCODE -ne 0) { throw "tar failed: $tarPath" }
}

function Write-Ar([string]$outFile, [object[]]$entries) {
    $enc = [System.Text.Encoding]::ASCII
    $ms = New-Object System.IO.MemoryStream
    $magic = $enc.GetBytes("!<arch>`n")
    $ms.Write($magic, 0, $magic.Length)
    foreach ($e in $entries) {
        $name = [string]$e.Name
        $data = [byte[]]$e.Data
        $header = ($name.PadRight(16) + "0".PadRight(12) + "0".PadRight(6) + "0".PadRight(6) + "100644".PadRight(8) + ([string]$data.Length).PadRight(10) + "``" + "`n")
        if ($header.Length -ne 60) { throw "ar header length $($header.Length) for $name" }
        $hb = $enc.GetBytes($header)
        $ms.Write($hb, 0, 60)
        $ms.Write($data, 0, $data.Length)
        if ($data.Length % 2 -eq 1) { $ms.WriteByte(10) }
    }
    [System.IO.File]::WriteAllBytes($outFile, $ms.ToArray())
    $ms.Dispose()
}

Write-Host "[1/5] Publishing self-contained Linux build ($Runtime)..."
$pubDir = Join-Path $out "publish"
dotnet publish src\KeyView.App.Avalonia\KeyView.App.Avalonia.csproj -c Release -r $Runtime --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false -o $pubDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
$published = Get-ChildItem $pubDir -File
if (-not (Test-Path (Join-Path $pubDir "keyview"))) { throw "Published 'keyview' binary not found in $pubDir" }

Write-Host "[2/5] Staging portable folder (binary + icon pack + .desktop + installers)..."
$stageTar = Join-Path $out "stage-tar"
New-Item -ItemType Directory -Force -Path $stageTar | Out-Null
Copy-Item "$pubDir\*" $stageTar -Recurse -Force
Copy-Item LICENSE, OPEN-SOURCE-CERTIFICATE.md, README.md -Destination $stageTar -Force
Write-Lf (Join-Path $root "packaging\linux\install.sh") (Join-Path $stageTar "install.sh")
Write-Lf (Join-Path $root "packaging\linux\uninstall.sh") (Join-Path $stageTar "uninstall.sh")
Write-Lf (Join-Path $root "packaging\linux\keyview.desktop") (Join-Path $stageTar "keyview.desktop")
New-Item -ItemType Directory -Force -Path (Join-Path $stageTar "icons") | Out-Null
Copy-Item (Join-Path $root "assets\icon-pack\hicolor") (Join-Path $stageTar "icons\hicolor") -Recurse -Force

Write-Host "[3/5] Packing portable tar.gz..."
$tarPath = Join-Path $out "Key-View-v$Version-$Runtime.tar.gz"
New-TarGz $tarPath $stageTar

Write-Host "[4/5] Building .deb package..."
$debStage = Join-Path $out "deb"
$dataRoot = Join-Path $debStage "data"
$ctrlRoot = Join-Path $debStage "control"
New-Item -ItemType Directory -Force -Path $dataRoot, $ctrlRoot | Out-Null
$optDir = Join-Path $dataRoot "opt\keyview"
$binDir = Join-Path $dataRoot "usr\bin"
$appDir = Join-Path $dataRoot "usr\share\applications"
$iconDir = Join-Path $dataRoot "usr\share\icons\hicolor"
$docDir = Join-Path $dataRoot "usr\share\doc\keyview"
New-Item -ItemType Directory -Force -Path $optDir, $binDir, $appDir, $iconDir, $docDir | Out-Null
Copy-Item "$pubDir\*" $optDir -Recurse -Force
Copy-Item LICENSE, OPEN-SOURCE-CERTIFICATE.md, README.md -Destination $optDir -Force
Write-Lf (Join-Path $root "packaging\linux\install.sh") (Join-Path $optDir "install.sh")
Write-Lf (Join-Path $root "packaging\linux\uninstall.sh") (Join-Path $optDir "uninstall.sh")
Copy-Item LICENSE, OPEN-SOURCE-CERTIFICATE.md, README.md -Destination $docDir -Force
Copy-Item (Join-Path $docDir "LICENSE") (Join-Path $docDir "copyright") -Force
Copy-Item (Join-Path $root "assets\icon-pack\hicolor\*") $iconDir -Recurse -Force
Write-Lf (Join-Path $root "packaging\linux\keyview.desktop") (Join-Path $appDir "keyview.desktop")
$launcher = Join-Path $binDir "keyview"
[System.IO.File]::WriteAllText($launcher, "#!/bin/sh`nexec /opt/keyview/keyview `"`$@`"`n", (New-Object System.Text.ASCIIEncoding))
$sizeKb = [int]((Get-ChildItem $dataRoot -Recurse -File | Measure-Object -Property Length -Sum).Sum / 1024)

$controlText = @"
Package: keyview
Version: $Version
Section: utils
Priority: optional
Architecture: $DebArch
Installed-Size: $sizeKb
Depends: libx11-6, libice6, libsm6, libfontconfig1, libxext6, libxrandr2, libxi6, libxcursor1, libicu | libicu72 | libicu74 | libicu76
Maintainer: Johan Wilhelm van Antwerp - Ionity Global (Pty) Ltd <ai@ionity.today>
Homepage: https://key-scan.ionity.co.za
Description: Key-View by Ionity Global - floating KEYS orb, smart key & credential scanner
 Floating KEYS orb that shows active API/AI keys, SSH keys, certificates,
 .env files and CLI connectors on your machine, locally and privately.
 Open source under the MIT License. Includes a hicolor icon pack and
 a freedesktop .desktop launcher.
"@
[System.IO.File]::WriteAllText((Join-Path $ctrlRoot "control"), ($controlText -replace "`r`n", "`n") + "`n", (New-Object System.Text.ASCIIEncoding))
$postinst = @"
#!/bin/sh
set -e
chmod 755 /opt/keyview/keyview /usr/bin/keyview 2>/dev/null || true
if command -v gtk-update-icon-cache >/dev/null 2>&1; then gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor >/dev/null 2>&1 || true; fi
if command -v update-desktop-database >/dev/null 2>&1; then update-desktop-database -q /usr/share/applications >/dev/null 2>&1 || true; fi
exit 0
"@
$postrm = @"
#!/bin/sh
set -e
if command -v gtk-update-icon-cache >/dev/null 2>&1; then gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor >/dev/null 2>&1 || true; fi
if command -v update-desktop-database >/dev/null 2>&1; then update-desktop-database -q /usr/share/applications >/dev/null 2>&1 || true; fi
exit 0
"@
[System.IO.File]::WriteAllText((Join-Path $ctrlRoot "postinst"), ($postinst -replace "`r`n", "`n") + "`n", (New-Object System.Text.ASCIIEncoding))
[System.IO.File]::WriteAllText((Join-Path $ctrlRoot "postrm"), ($postrm -replace "`r`n", "`n") + "`n", (New-Object System.Text.ASCIIEncoding))

$controlTar = Join-Path $debStage "control.tar.gz"
$dataTar = Join-Path $debStage "data.tar.gz"
New-TarGz $controlTar $ctrlRoot
New-TarGz $dataTar $dataRoot
$debPath = Join-Path $out "keyview_${Version}_${DebArch}.deb"
$enc = [System.Text.Encoding]::ASCII
Write-Ar $debPath @(
    @{ Name = "debian-binary"; Data = $enc.GetBytes("2.0`n") },
    @{ Name = "control.tar.gz"; Data = [System.IO.File]::ReadAllBytes($controlTar) },
    @{ Name = "data.tar.gz"; Data = [System.IO.File]::ReadAllBytes($dataTar) }
)

Write-Host "[5/5] Checksums..."
$lines = @()
foreach ($f in @($tarPath, $debPath)) {
    $h = (Get-FileHash $f -Algorithm SHA256).Hash.ToLower()
    $lines += "$h  $(Split-Path $f -Leaf)"
}
$sums = Join-Path $out "SHA256SUMS-linux.txt"
$lines | Set-Content -Path $sums -Encoding ascii

Write-Host ""
Write-Host "  Portable: $tarPath ($([math]::Round((Get-Item $tarPath).Length / 1MB, 1)) MB)"
Write-Host "  Debian:   $debPath ($([math]::Round((Get-Item $debPath).Length / 1MB, 1)) MB)"
Write-Host "  Sums:     $sums"
$lines | ForEach-Object { Write-Host "  $_" }
