<#
.SYNOPSIS
  Build Freefall.exe native Windows desktop app (System Tray, Companion Drop 60 FPS Overlay, Popover, Onboarding, Settings, History).
  Zero external SDK required — compiles directly with Windows' built-in .NET Framework 4.8 C# compiler.
#>
param(
  [switch]$RunAfterBuild
)

$ErrorActionPreference = "Stop"
$Here = $PSScriptRoot
$Root = (Resolve-Path (Join-Path $Here "..")).Path
$OutDir = Join-Path $Here "build"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $Csc)) {
  throw "Built-in Windows C# compiler not found at $Csc"
}

$WpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$ExePath = Join-Path $OutDir "Freefall.exe"

$Refs = @(
  "/r:System.dll",
  "/r:System.Core.dll",
  "/r:System.Drawing.dll",
  "/r:System.Net.Http.dll",
  "/r:System.Security.dll",
  "/r:$WpfDir\System.Speech.dll",
  "/r:System.Web.Extensions.dll",
  "/r:System.Windows.Forms.dll",
  "/r:System.Xaml.dll",
  "/r:$WpfDir\WindowsBase.dll",
  "/r:$WpfDir\PresentationCore.dll",
  "/r:$WpfDir\PresentationFramework.dll",
  "/r:$WpfDir\UIAutomationClient.dll",
  "/r:$WpfDir\UIAutomationTypes.dll"
)

$Sources = @(
  (Join-Path $Here "src\NativeWindows.cs"),
  (Join-Path $Here "src\SessionEngine.cs"),
  (Join-Path $Here "src\OverlayWindow.cs"),
  (Join-Path $Here "src\FreefallWindowsApp.cs")
)

Write-Host "Compiling Freefall for Windows -> $ExePath ..."
& $Csc /nologo /target:winexe /optimize+ /nowarn:4014 /out:$ExePath @Refs @Sources
if ($LASTEXITCODE -ne 0) {
  throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Built successfully: $ExePath"
if ($RunAfterBuild) {
  Start-Process -FilePath $ExePath
}
