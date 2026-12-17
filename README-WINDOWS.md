# Freefall for Windows

A native Windows twin of the macOS `Freefall.app` (`app/`). Same Python brain
(`src/freefall/`), same WebSocket protocol v1, same features — rebuilt with
WPF, Win32 and UI Automation.

## Install

```powershell
irm https://raw.githubusercontent.com/thelilcapi/freefall/main/install.ps1 | iex
```

Or download Freefall-Windows.zip from https://github.com/thelilcapi/freefall/releases, unzip, run Freefall.cmd.

## Run it

```powershell
.\Freefall.cmd            # sets up .venv, builds winapp\build\Freefall.exe, launches it
.\Freefall.cmd -Rebuild   # force a rebuild
```

Requirements: Windows 10/11 and either [uv](https://docs.astral.sh/uv/) or
Python 3.11+. No Visual Studio, .NET SDK or Rust needed — the app compiles with
the C# compiler that ships with Windows (`.NET Framework 4.8`).

Build only: `powershell -ExecutionPolicy Bypass -File winapp\build.ps1`

## What is in the app

| macOS (`app/`)                     | Windows (`winapp/src/`)                               |
| ---------------------------------- | ----------------------------------------------------- |
| Menu bar extra + popover           | Tray icon + 360 px command box (`PopoverWindow`)      |
| Companion Drop overlay             | 60 FPS transparent overlay, click-through, hidden from capture (`OverlayWindow.cs`) |
| Onboarding (5 pages)               | `OnboardingWindow`                                    |
| Settings (7 panes)                 | `SettingsWindow`                                      |
| History + six clocks               | `HistoryWindow`                                       |
| Keychain                           | Windows DPAPI (`CredentialVault`)                     |
| Accessibility API                  | UI Automation (`UiaBridge`), password fields skipped  |
| CGEvent / background events        | `SendInput` (Drive) and `PostMessage` (Background)    |
| AVAudio / speech                   | WinMM 24 kHz PCM16 + SAPI voice                        |

## Shortcuts

- `Ctrl+Space` (hold) — talk
- `Ctrl+Shift+Space` — open the command box
- `Esc` `Esc` — stop everything (global kill switch)

## Modes

`Dry-run` (plan only), `Background` (acts without moving your cursor),
`Drive` (real mouse and keyboard, needs consent), `Guide` (points and draws,
never acts).

## Safety

- Risky actions need confirmation; a timeout counts as "no".
- Password fields are never read or typed into.
- API keys are encrypted with DPAPI and scrubbed from the brain's inherited
  environment and logs.
- App and brain prove each other with an HMAC-SHA256 owner token on the
  loopback WebSocket.

## Verify

```powershell
winapp\build\Freefall.exe --self-test <dir>          # real session against the brain, writes selftest-result.txt
winapp\build\Freefall.exe --shot popover out.png     # render a window offscreen (popover|onboarding|settings|history)
.venv\Scripts\pytest.exe tests\test_windows_app.py
```
