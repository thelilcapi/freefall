@echo off
rem Freefall for Windows: one-click setup, build and launch (the Windows twin of `make app` on macOS).
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0run-windows.ps1" %*
exit /b %ERRORLEVEL%
