# save-env-keys.ps1 - prompts for environment variable values and saves them to your User environment (Windows).
# Nothing else: no network calls, no DNS, no files. ASCII only (Windows PowerShell 5.1+).
#
# Run:
#   powershell -ExecutionPolicy Bypass -File ".\tools\save-env-keys.ps1"

$ErrorActionPreference = 'Stop'
$saved = New-Object System.Collections.ArrayList

function Save-Key([string]$Name) {
    while ($true) {
        $raw = Read-Host ("Paste value for {0}" -f $Name)
        $val = if ($null -eq $raw) { '' } else { $raw.Trim() }
        if ($val.Length -eq 0) {
            Write-Host "  Nothing pasted - try again (or Ctrl+C to cancel)." -ForegroundColor Yellow
            continue
        }
        [Environment]::SetEnvironmentVariable($Name, $val, 'User')
        [void]$saved.Add($Name)
        Write-Host ("  Saved {0} to User environment ({1} chars)." -f $Name, $val.Length) -ForegroundColor Green
        return
    }
}

$DefaultName = 'CLOUDFLARE_API_TOKEN'
Write-Host ""
Write-Host "Save Environment Key (User scope)" -ForegroundColor Cyan
Write-Host "Press Enter to keep the suggested name, or type another variable name." -ForegroundColor DarkGray
$name = Read-Host ("Variable name [{0}]" -f $DefaultName)
if ($null -eq $name -or $name.Trim().Length -eq 0) { $name = $DefaultName } else { $name = $name.Trim() }

Save-Key $name

# Optional: add more keys, one prompt per key (press Enter on an empty name to finish)
while ($true) {
    $more = Read-Host "Another variable name (Enter to finish)"
    if ($null -eq $more -or $more.Trim().Length -eq 0) { break }
    Save-Key $more.Trim()
}

Write-Host ""
Write-Host "Done. Saved keys (User environment):" -ForegroundColor Cyan
foreach ($k in $saved) {
    $v = [Environment]::GetEnvironmentVariable($k, 'User')
    $len = if ($null -eq $v) { 0 } else { $v.Length }
    Write-Host ("  {0} = set ({1} chars)" -f $k, $len)
}
Write-Host "Tip: clear your clipboard with:  cmd /c `"echo off | clip`"" -ForegroundColor DarkGray
