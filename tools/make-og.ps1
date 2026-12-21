# Generates site/assets/og-image.png (1200x630) for Key-View by Ionity Global.
# ASCII-only so Windows PowerShell 5.1 parses it cleanly.
param([string]$RepoRoot = (Resolve-Path "$PSScriptRoot\..").Path)

Add-Type -AssemblyName System.Drawing
$W = 1200; $H = 630
$bmp = New-Object System.Drawing.Bitmap($W, $H, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

# Background
$bgRect = New-Object System.Drawing.Rectangle(0, 0, $W, $H)
$bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($bgRect, [System.Drawing.Color]::FromArgb(9, 14, 28), [System.Drawing.Color]::FromArgb(4, 6, 13), 115)
$g.FillRectangle($bgBrush, $bgRect)

# Radial glows
function Add-Glow([int]$cx, [int]$cy, [int]$r, [System.Drawing.Color]$color, [int]$alpha) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddEllipse($cx - $r, $cy - $r, $r * 2, $r * 2)
    $pgb = New-Object System.Drawing.Drawing2D.PathGradientBrush($path)
    $pgb.CenterColor = [System.Drawing.Color]::FromArgb($alpha, $color.R, $color.G, $color.B)
    $pgb.SurroundColors = @([System.Drawing.Color]::FromArgb(0, $color.R, $color.G, $color.B))
    $g.FillPath($pgb, $path)
    $pgb.Dispose(); $path.Dispose()
}
Add-Glow 920 320 420 ([System.Drawing.Color]::FromArgb(0, 210, 255)) 90
Add-Glow 1010 470 300 ([System.Drawing.Color]::FromArgb(51, 102, 255)) 100
Add-Glow 150 600 320 ([System.Drawing.Color]::FromArgb(155, 123, 255)) 45

# Subtle rings
$ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(26, 0, 210, 255), 2)
$g.DrawEllipse($ringPen, 760, -40, 620, 620)
$g.DrawEllipse($ringPen, 830, 60, 420, 420)
$ringPen.Dispose()

# Orb mark
$orb = [System.Drawing.Image]::FromFile((Join-Path $RepoRoot "assets\branding\keyview-orb-512.png"))
$g.DrawImage($orb, 812, 138, 340, 340)
$orb.Dispose()

# Text
function New-Font([float]$px, [System.Drawing.FontStyle]$style) {
    return New-Object System.Drawing.Font("Segoe UI", $px, $style, [System.Drawing.GraphicsUnit]::Pixel)
}
$white = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(234, 242, 255))
$muted = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(143, 163, 196))
$cyan  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(0, 210, 255))

$fPill  = New-Font 20 ([System.Drawing.FontStyle]::Bold)
$fTitle = New-Font 82 ([System.Drawing.FontStyle]::Bold)
$fSub   = New-Font 27 ([System.Drawing.FontStyle]::Regular)
$fFoot  = New-Font 19 ([System.Drawing.FontStyle]::Regular)

# Pill
$g.FillRectangle($cyan, 76, 78, 10, 10)
$g.DrawString("OPEN SOURCE  |  MIT LICENSE  |  v1.2.0", $fPill, $cyan, 98, 70)
# Title + gradient accent bar
$g.DrawString("Key-View", $fTitle, $white, 68, 118)
$gradRect = New-Object System.Drawing.Rectangle(76, 222, 250, 8)
$gradBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($gradRect, [System.Drawing.Color]::FromArgb(51, 102, 255), [System.Drawing.Color]::FromArgb(0, 210, 255), 0)
$g.FillRectangle($gradBrush, $gradRect)
$g.DrawString("by Ionity Global", (New-Font 34 ([System.Drawing.FontStyle]::Bold)), $muted, 74, 244)
$g.DrawString("The floating KEYS orb for Windows.", $fSub, $white, 74, 324)
$g.DrawString("Keys | SSH | certificates | localhost | CLI | Activity log", $fSub, $muted, 74, 364)
$g.DrawString("key-scan.ionity.co.za   |   github.com/Ionity-Global-Pty-Ltd/Key-View", $fFoot, $cyan, 74, 556)
$g.DrawString("(c) 2018-2026 Antwerp Designs | Ionity Global (Pty) Ltd", $fFoot, $muted, 74, 586)

$out = Join-Path $RepoRoot "site\assets\og-image.png"
$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
Write-Host "Wrote $out"
