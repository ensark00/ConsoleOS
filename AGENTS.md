# AGENTS.md — ConsoleOS Engineering Guide

This file documents the architecture, build commands, conventions, and verification steps for **ConsoleOS**, an original, open-source, controller-first Windows console shell and workspace environment built with C# / .NET 8 and WPF.

## 1. Repository Layout

- `ConsoleOS.sln` — Main Visual Studio / .NET 8 solution
- `NuGet.Config` — Local offline-compatible NuGet config pointing to `%USERPROFILE%\.nuget\packages`
- `src/ConsoleOS.Core/` — Platform-agnostic domain models, service contracts, settings, profile persistence, security (PBKDF2 PIN hashing), deduplication, search, localization (`tr-TR` / `en-US`), logging, media indexing, notifications
- `src/ConsoleOS.Windows/` — Windows x64 implementations:
  - `Discovery/` — Start Menu `.lnk` (`IShellLinkW`), Desktop shortcuts, Installed Win32 registry apps, Microsoft Store / MSIX (`PackageManager`), Steam (`libraryfolders.vdf` / `appmanifest_*.acf`), Epic Games (`Manifests\*.item`), GOG (`HKLM\...\GOG.com\Games`), Xbox (`MicrosoftGame.Config` / GamingServices), custom folders, manual `.exe` entries
  - `Icons/` — High-resolution icon extraction (`SHGetImageList` jumbo 256px / `ExtractIconEx` / MSIX logo / Steam artwork) + disk caching + original generated fallback cards
  - `Input/` — `XInput1_4.dll` polling + Raw Input / HID support for Sony DualSense / DualShock 4 + unified `ControllerNavigationManager` + optional Virtual Mouse (`SendInput`)
  - `Windows/` — Running window enumeration (`EnumWindows`, `DwmGetWindowAttribute`), focus switching, minimize/maximize/close, move to target monitor, game-active detection
  - `System/` — Multi-monitor detection (`EnumDisplayMonitors`, `GetDpiForMonitor`, `EnumDisplaySettings`), Core Audio (`IMMDeviceEnumerator` / `IAudioEndpointVolume` / output device enumeration), Network status, System metrics, Safe startup (`HKCU\...\Run`), Power actions, Screenshot capture, File Manager (`SHGetKnownFolderPath`, `SHFileOperation` Recycle Bin, thumbnails)
- `src/ConsoleOS.App/` — Original GPU-accelerated WPF UI:
  - Original geometric emblem, synthesized chime audio, 3-second boot sequence, avatar profile selector, multi-monitor & companion panel (`CompanionWindow`), Home horizontal cards with dynamic blurred backdrop, Games/Apps library, File Manager, Media Center, Global Search + Virtual On-Screen Keyboard, Quick Control Center, Settings Center
- `src/ConsoleOS.Setup/` — Native Windows x64 installer & uninstaller (`ConsoleOS.Setup.exe`)
- `tests/ConsoleOS.Tests/` — Self-contained automated test suite (`dotnet run`)

## 2. Build & Test Commands (Windows PowerShell)

Always set `APPDATA` inside the workspace if running inside a restricted sandbox so NuGet does not fail reading user profile config:

```powershell
$env:APPDATA = "$PWD\.nuget-appdata"
New-Item -ItemType Directory -Force -Path $env:APPDATA | Out-Null

# Build entire solution
dotnet build ConsoleOS.sln -c Debug --configfile NuGet.Config

# Run automated tests
dotnet run --project tests\ConsoleOS.Tests\ConsoleOS.Tests.csproj -c Debug --configfile NuGet.Config

# Publish self-contained / portable Release x64
dotnet publish src\ConsoleOS.App\ConsoleOS.App.csproj -c Release -r win-x64 --self-contained false -o artifacts\publish\ConsoleOS-win-x64 --configfile NuGet.Config
```

## 3. Architectural Decisions & Constraints

- **100% Original Visual & Audio Identity**: Never use third-party commercial logos, boot videos, copyrighted audio, or exact UI clones. All emblems, themes, and boot chimes are original creations.
- **Safety & OS Integrity**: Never replace `explorer.exe` shell, never bypass UAC or Secure Desktop, never hide power actions without confirmation, never fabricate playtime or system stats.
- **Multi-Monitor Coordinate Safety**: Convert between physical screen pixels (`MONITORINFOEX` / `Screen.Bounds`) and WPF DIPs using each target monitor's real DPI scale (`GetDpiForMonitor` / `VisualTreeHelper.GetDpi`).
- **Controller Isolation**: Pause ConsoleOS menu navigation whenever an external game or app holds foreground focus; only the user-configured Quick Control Center hotkey/chord reactivates ConsoleOS.
- **Real Errors Only**: Unsupported or OS-restricted operations (e.g., exclusive fullscreen overlay restrictions, Windows notification listener permissions, file ACL errors) must surface clear, honest messages to the user.

## 4. Handoff Rule

After completing any milestone or build/test run, update `PROGRESS.md` with exact completed items, observed build/test outputs, known hardware-dependent gaps, and next actions.
