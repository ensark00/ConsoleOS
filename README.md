# ConsoleOS

[Türkçe Dokümantasyon (README.tr.md)](README.tr.md)

**ConsoleOS** is an open-source, original, controller-first Windows console shell and desktop environment built with **C# / .NET 8 and WPF**. Inspired by modern console ergonomics, it turns a Windows PC into a cohesive living-room and multi-monitor gaming/productivity environment without altering Windows system shells or security mechanisms.

---

## Core Capabilities

- **Original Visual & Audio Identity**: Custom geometric ConsoleOS emblem, GPU-accelerated ~3.4s converging-particle boot animation (`Full`, `Fast`, `None`, skippable), and original synthesized PCM audio chimes.
- **Local Multi-Profile System**: Large avatar cards, per-profile theme accent, pins, favorites, recents, controller/UI preferences, optional PBKDF2-SHA256 Profile PIN (explicitly separate from Windows account security), and configurable startup profile flow.
- **Multi-Monitor & Dual-Monitor Modes**:
  - **Console Mode**: Fullscreen ConsoleOS on your chosen display while other monitors remain normal Windows desktop.
  - **Extended Console Mode**: Opens a dedicated **Companion Panel** on a second monitor with live CPU/RAM/Battery/Network telemetry, media controls, running apps, Steam active downloads, and pinned shortcuts.
  - **Multi-Screen Launching**: Per-card options to *Open on This Screen*, *Open on Other Screen*, or *Set Default Screen*, plus automatic relocation if a monitor disconnects and PerMonitorV2 DPI scaling.
- **Automatic App & Game Discovery**: Discovers Steam (`libraryfolders.vdf` / `appmanifest_*.acf`), Epic Games (`Manifests\*.item`), GOG, Xbox (`MicrosoftGame.Config`), Microsoft Store / MSIX (`PackageManager`), Start Menu & Desktop `.lnk`/`.url`, Win32 Uninstall registry apps, custom folders, and manual `.exe` entries—with smart deduplication and high-res icon/card caching.
- **Controller-First Navigation & Virtual Mouse**: XInput (Xbox) + native Raw Input reports (Sony DualSense & DualShock 4), dynamic button glyphs (`A/B/X/Y` vs `Cross/Circle/Square/Triangle`), deadzone/repeat/rumble settings, game-foreground input isolation, optional **Virtual Mouse Mode**, and an on-screen **Virtual Keyboard**.
- **Quick Control Center (`F12` inside ConsoleOS / global `Ctrl+Shift+Space` / `LB+RB+Start`)**: Running window task switcher (Focus, Minimize, Maximize, Close), Core Audio master volume & output device selector, mic mute, media transport, display selector, screenshot capture, Do Not Disturb, Switch to Desktop, and confirmed Sleep/Restart/Shutdown actions.
- **ConsoleOS File Manager & Media Center**: Known folders, drives, pinned folders, async non-blocking search, copy/move/rename/new folder, Recycle Bin deletion with confirmation, multi-select, photo viewer, video & music player, and global categorized search.
- **Bilingual UI**: Live switching between **Turkish (`tr-TR`)** and **English (`en-US`)**.

---

## Known Windows Limitations (Honest Scope)

- **Exclusive Fullscreen Games**: Windows DXGI exclusive fullscreen prevents non-system windows from rendering on top. Use **Borderless Windowed** mode in games for seamless Quick Control Center overlays; ConsoleOS notes this directly in the overlay.
- **Windows Notification Listener**: Unpackaged desktop apps may be restricted by Windows Privacy settings when reading system toast notifications; ConsoleOS manages its own in-app notification center cleanly without faking OS access.
- **Default Audio Output Switching**: Switching default Windows audio output relies on Windows COM `IPolicyConfig`; if restricted on a specific Windows build, ConsoleOS falls back to opening `ms-settings:sound`.
- **Sony DualSense / DualShock 4**: Native standard USB/Bluetooth report parsing is implemented and fixture-tested. Physical controllers and third-party driver combinations still require hands-on testing; rumble is supported through XInput only.

---

## Architecture & Build

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for full architecture details.

### Prerequisites
- Windows 10 (19041+) or Windows 11 x64
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Build & Test

```powershell
# Build entire solution
dotnet build ConsoleOS.sln -c Release

# Run automated tests
dotnet run --project tests\ConsoleOS.Tests\ConsoleOS.Tests.csproj -c Release

# Publish portable Windows x64 build
dotnet publish src\ConsoleOS.App\ConsoleOS.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist\ConsoleOS-Portable-win-x64
```

### Installation & Uninstallation
- **Portable**: Run `ConsoleOS.exe` directly from the published folder.
- **Installer (`ConsoleOS.Setup.exe`)**: Installs to `%LocalAppData%\Programs\ConsoleOS` (no UAC elevation required), creates Start Menu shortcuts, optionally registers auto-start on Windows sign-in (`HKCU\...\Run`), and registers a clean uninstaller in Windows Installed Apps that never deletes your personal files.

---

## Third-Party Dependencies & Licenses

- **ConsoleOS**: [MIT License](LICENSE)
- **.NET 8 Runtime & WPF / Windows SDK (`Microsoft.Windows.SDK.NET.Ref`)**: MIT License (Microsoft Corporation)
- **Zero external third-party NuGet dependencies** are bundled in the application.


## Download
Download the portable Windows x64 executable from [GitHub Releases](https://github.com/ensark00/ConsoleOS/releases). See [release notes (English / Türkçe)](RELEASE_NOTES.md) for the latest portable build, verification and hardware limitations. Controller battery estimates are supported by XInput only when the device reports a known wireless battery level. Native Sony battery telemetry is unavailable.