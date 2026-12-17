<#
.SYNOPSIS
  Set up the Python brain (.venv), build winapp\build\Freefall.exe and launch it.
.PARAMETER Rebuild
  Force a rebuild of Freefall.exe even if it is up to date.
.PARAMETER NoLaunch
  Only set up and build; do not start the app.
#>
param(
  [switch]$Rebuild,
  [switch]$NoLaunch
)

$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot
$VenvPy = Join-Path $Root ".venv\Scripts\python.exe"

# 1. Python brain
if (-not (Test-Path $VenvPy)) {
  $uv = Get-Command uv -ErrorAction SilentlyContinue
  if (-not $uv) {
    $local = Join-Path $env:USERPROFILE ".local\bin\uv.exe"
    if (Test-Path $local) { $uv = $local } else { $uv = $null }
  } else { $uv = $uv.Source }

  if ($uv) {
    Write-Host "Creating Python brain environment with uv ..."
    & $uv venv --python 3.13 (Join-Path $Root ".venv")
    if ($LASTEXITCODE -ne 0) { throw "uv venv failed" }
    & $uv pip install --python $VenvPy -e "$Root[voice]"
    if ($LASTEXITCODE -ne 0) { throw "uv pip install failed" }
  } else {
    $py = Get-Command py -ErrorAction SilentlyContinue
    if (-not $py) { throw "Python 3.11+ (or uv) is required. Install uv from https://docs.astral.sh/uv/ and run again." }
    Write-Host "Creating Python brain environment with py ..."
    & py -3 -m venv (Join-Path $Root ".venv")
    if ($LASTEXITCODE -ne 0) { throw "python venv failed" }
    & $VenvPy -m pip install -e "$Root[voice]"
    if ($LASTEXITCODE -ne 0) { throw "pip install failed" }
  }
}

# 2. Native app
$Exe = Join-Path $Root "winapp\build\Freefall.exe"
$needBuild = $Rebuild -or -not (Test-Path $Exe)
if (-not $needBuild) {
  $exeTime = (Get-Item $Exe).LastWriteTimeUtc
  $newer = Get-ChildItem (Join-Path $Root "winapp\src\*.cs") | Where-Object { $_.LastWriteTimeUtc -gt $exeTime }
  if ($newer) { $needBuild = $true }
}
if ($needBuild) {
  & (Join-Path $Root "winapp\build.ps1")
}

# 3. Launch
if (-not $NoLaunch) {
  Write-Host "Starting Freefall (look for the tray icon; Ctrl+Shift+Space opens the command box) ..."
  Start-Process -FilePath $Exe -WorkingDirectory $Root
}
