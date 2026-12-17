<#
.SYNOPSIS
  One-line installer for Freefall for Windows.
  Usage (PowerShell):
    irm https://raw.githubusercontent.com/thelilcapi/freefall/main/install.ps1 | iex
#>
$ErrorActionPreference = "Stop"
$Repo = if ($env:FREEFALL_REPO) { $env:FREEFALL_REPO } else { "thelilcapi/freefall" }
$Dest = Join-Path $env:LOCALAPPDATA "Freefall"

Write-Host "Installing Freefall for Windows from github.com/$Repo -> $Dest"

# 1. uv (Python manager) if missing
$uv = Get-Command uv -ErrorAction SilentlyContinue
if (-not $uv -and -not (Test-Path "$env:USERPROFILE\.local\bin\uv.exe")) {
  Write-Host "Installing uv ..."
  powershell -NoProfile -ExecutionPolicy Bypass -Command "irm https://astral.sh/uv/install.ps1 | iex"
}

# 2. Download source
$zip = Join-Path $env:TEMP "freefall-main.zip"
Invoke-WebRequest "https://github.com/$Repo/archive/refs/heads/main.zip" -OutFile $zip -UseBasicParsing
$tmp = Join-Path $env:TEMP ("freefall-" + [guid]::NewGuid().ToString("N"))
Expand-Archive $zip -DestinationPath $tmp -Force
$src = Get-ChildItem $tmp -Directory | Select-Object -First 1
if (Test-Path $Dest) {
  Get-ChildItem $Dest -Force | Where-Object { $_.Name -ne ".venv" } | Remove-Item -Recurse -Force
} else { New-Item -ItemType Directory -Path $Dest | Out-Null }
Copy-Item "$($src.FullName)\*" $Dest -Recurse -Force
Remove-Item $tmp, $zip -Recurse -Force

# 3. Build + set up brain (no launch yet)
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Dest "run-windows.ps1") -NoLaunch
if ($LASTEXITCODE -ne 0) { throw "Setup failed" }

# 4. Shortcuts (Start menu + Desktop)
$exe = Join-Path $Dest "winapp\build\Freefall.exe"
$shell = New-Object -ComObject WScript.Shell
foreach ($dir in @([Environment]::GetFolderPath("Programs"), [Environment]::GetFolderPath("Desktop"))) {
  $lnk = $shell.CreateShortcut((Join-Path $dir "Freefall.lnk"))
  $lnk.TargetPath = $exe
  $lnk.WorkingDirectory = $Dest
  $lnk.Save()
}

Write-Host "Done. Starting Freefall (tray icon; Ctrl+Shift+Space opens the command box)."
Start-Process $exe -WorkingDirectory $Dest
