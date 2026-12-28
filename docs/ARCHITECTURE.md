# ConsoleOS Architecture

## Stack Selection & Rationale

ConsoleOS targets **Windows 10/11 (x64)** using **C# 12 / .NET 8 (`net8.0-windows10.0.19041.0`) + WPF (DirectX hardware-accelerated composition)** paired with Win32, COM, and WinRT APIs.

Why C#/.NET 8 + WPF instead of Electron or web-based shells?
1. **Low idle memory & CPU footprint**: Critical when ConsoleOS remains open alongside PC games and switches to low-overhead mode during gameplay.
2. **Direct native OS integration**: Seamless access to `XInput1_4.dll`, Raw Input HID, `EnumDisplayMonitors` + `GetDpiForMonitor`, COM Core Audio (`IMMDeviceEnumerator`, `IAudioEndpointVolume`), `IShellLinkW`, `SHFileOperation`, and WinRT `PackageManager` with zero external native-addon bridge.
3. **Zero third-party NuGet bloat**: Builds cleanly with the official .NET 8 SDK and Windows SDK Reference assemblies.

## Layer Separation

| Layer | Project | Responsibility |
|-------|---------|----------------|
| Domain & Core Services | `ConsoleOS.Core` | Models, Settings/Profile JSON persistence, PBKDF2-SHA256 PIN hashing, Deduplication, Categorized Search, Localization (`tr-TR`/`en-US`), Logging, Notifications, Media Indexing, Grid Navigation |
| Windows Integration | `ConsoleOS.Windows` | Multi-source App & Game Discovery, Icon/Card Cache, XInput + HID Controller Service, Virtual Mouse, Multi-Monitor & Per-Monitor DPI, Window Manager, Core Audio, File Manager, System Telemetry & Power |
| Console UI | `ConsoleOS.App` | Boot Animation & Synthesized Chime, Profile Selector, Home Screen, Games/Apps Library, File Manager, Media Center, Quick Control Center, Companion Panel (`CompanionWindow`), Search & Virtual Keyboard, Settings |
| Installer | `ConsoleOS.Setup` | User-space Windows x64 Installer & Uninstaller (`ConsoleOS.Setup.exe`) |
| Verification | `ConsoleOS.Tests` | Automated suite covering parsing, deduplication, persistence, PIN security, file operations, search, media, and navigation |
