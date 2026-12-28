# PROGRESS.md — ConsoleOS Development Log

Last Updated: 2026-12-28

## Completed
- [x] Solution & 5-project architecture (`ConsoleOS.sln`, `ConsoleOS.Core`, `ConsoleOS.Windows`, `ConsoleOS.App`, `ConsoleOS.Setup`, `ConsoleOS.Tests`).
- [x] Original visual & audio identity:
  - Geometric C-orbit emblem (`Assets/ConsoleOS.ico`, `Assets/ConsoleOS-logo.png`) and XAML vector graphics.
  - Synthesized PCM audio engine (`SynthesizedSoundEngine`) for boot chord and subtle UI feedback.
  - GPU-accelerated 3.4s boot animation (`BootOverlayControl`) with `Full`, `Fast`, `None`, sound toggle, and skip support.
- [x] Local multi-profile system (`ProfileService`, `ProfileOverlayControl`):
  - Avatar cards, accent colors, per-profile pins/favorites/recents, controller/UI preferences.
  - Optional PBKDF2-HMAC-SHA256 Profile PIN with explicit notice that it does not replace Windows account security.
  - Startup modes: `AlwaysSelect`, `AutoLast`, `SkipIfSingle`.
- [x] Multi-monitor & dual-monitor support (`DisplayService`, `MainWindow`, `CompanionWindow`):
  - Auto-detection of displays, PerMonitorV2 DPI scaling, refresh rates, portrait/landscape.
  - Mode A (`ConsoleOnly`), Mode B (`ExtendedCompanion` with `CompanionWindow`), Mode C (`MultiScreen` per-app target monitor launch).
  - Automatic recovery to a visible display on hot-plug/disconnect.
- [x] Windows discovery & caching (`ConsoleOS.Windows/Discovery`, `IconCacheService`):
  - Steam (`libraryfolders.vdf` / `appmanifest_*.acf`), Epic Games (`Manifests\*.item`), GOG, Xbox (`MicrosoftGame.Config`), Microsoft Store / MSIX (`PackageManager`), Start Menu & Desktop `.lnk`/`.url`, Win32 Uninstall registry, custom folders, manual `.exe` entries.
  - Deduplication (`DeduplicationService`) and 256px icon / generated cover card caching.
- [x] Controller & input (`XInputAndHidControllerService`):
  - XInput 1.4 (up to 4 slots), Raw Input HID detection for DualSense / DualShock 4, dynamic Xbox/PlayStation glyphs, deadzone, repeat rate, rumble, Virtual Mouse Mode (`SendInput`), Virtual On-Screen Keyboard (`VirtualKeyboardControl`), and foreground game input isolation.
- [x] Quick Control Center (`QuickControlOverlay`), Window Task Switcher (`WindowManagerService`), File Manager (`FilesView` / `FileManagerService` with Recycle Bin & async search), Media Center (`MediaView` / `MediaLibraryService`), Global Search (`SearchOverlayControl`), Settings Center (`SettingsView`), and Turkish/English localization (`LocalizationService`).
- [x] Windows x64 Release build & native Installer (`ConsoleOS.Setup.exe`).
- [x] GitHub readiness (`README.md`, `README.tr.md`, `LICENSE`, `CONTRIBUTING.md`, `CHANGELOG.md`, `SECURITY.md`, `.gitignore`, `.github/ISSUE_TEMPLATE/*`, `.github/workflows/build-and-test.yml`, `installer/ConsoleOS.iss`, `docs/*`).

## Latest Build & Test Results
- `ConsoleOS.sln` Debug build: **0 warnings, 0 errors**.
- `ConsoleOS.Tests` (Debug & Release): **9 passed, 0 failed** (Steam VDF/ACF, Epic JSON, Custom folder discovery, Deduplication, Settings/Profile/PIN persistence, File Manager operations & error reporting, Grid navigation, Categorized Search, Media indexing & Localization).
- Release win-x64 self-contained publish:
  - `dist\ConsoleOS-Portable-win-x64\ConsoleOS.exe` (~187.7 MB) — verified launching and staying alive cleanly for 4s smoke check.
  - `dist\ConsoleOS-Installer-win-x64\ConsoleOS.Setup.exe` (~153.7 MB) with staged `payload\`.

## Known Hardware-Dependent / OS Limitations (Not Automated)
- Physical Xbox / DualSense / DualShock 4 controller buttons, rumble, and hot-disconnect notifications require physical controller hardware (see `docs/CONTROLLER_TEST_CHECKLIST.md`).
- Live multi-monitor hot-plugging, mixed-DPI positioning across physical screens, and Companion Panel on a physical second monitor require multi-display hardware.
- Windows exclusive fullscreen (DXGI) games may prevent non-system overlays from appearing above the game; Borderless Windowed mode is recommended.

## Next Steps (For Maintainers)
- Run `docs/CONTROLLER_TEST_CHECKLIST.md` on target multi-monitor & controller hardware and capture real screenshots via `docs/SCREENSHOT_GUIDE.md`.
- Initialize git repository and push to GitHub (`git init`, `git add .`, `git commit`, `git push`).

## Codex continuation — 2026-12-28
- Original project inspected, including AGENTS.md, README.md, README.tr.md and existing PROGRESS.md. Original was not a Git repository. Its files were copied into the authorized local workspace; the original scratch tree was left untouched.
- Baseline Debug build (single MSBuild node) succeeded with 0 warnings and 0 errors. Baseline tests: 9/9 passed.
- Added native Sony Raw Input registration and report parsing for standard DualSense/DS4 USB and Bluetooth reports, while retaining XInput. Removed the prior detection-only path and prevented repeated global chord triggers and duplicate virtual-mouse toggles. External fullscreen input remains isolated. Native Sony rumble is not implemented; XInput rumble is retained.
- Enabled directional focus and activation in quick panel, settings, app details and profile forms; enabled controller text entry and masked PIN entry; added profile avatar choices and per-profile Home recents. Added a global Ctrl+Shift+Space shortcut when Windows allows registration; F12 remains local. File-view Left/Right select sidebar/toolbar control navigation and Back returns to list navigation.
- Corrected monitor placement to use physical virtual-screen pixel bounds via SetWindowPos, including mixed DPI/negative monitor origins. Completed display DEVMODE size; companion opens without activating the other display. Existing app windows can be moved to requested monitor. Background library watchers resume after fullscreen/low-power mode.
- Improved icon extraction from real ICO/executable/resource sources, source-based cache invalidation, fallback behavior and progressive library updates. Existing opt-in Steam artwork behavior retained. Tests cover real icon extraction and cache invalidation.
- Preserved the original geometric boot animation and original chime. Reduced-motion setting is available before profile selection using the last profile. No proprietary boot assets added.
- Installer now refuses nonempty untracked directories and records installed files for safer removal. Existing untracked installations are left intact on removal. No installer/Windows settings were executed on the user's machine.
- Milestone Debug build: 0 warnings, 0 errors; test suite 11/11 passed (9 original plus Sony USB/Bluetooth fixtures and real icon cache).
- Hardware/manual verification outstanding: physical Sony/Xbox controllers, actual hot-plug/mixed-DPI displays, full UI navigation, exclusive fullscreen restrictions, and installer end-to-end. User was watching video, so no foreground UI/volume/startup interruption was attempted.
- Final Release solution build succeeded with 0 warnings, 0 errors. Final Release tests: 12/12 passed (additional live monitor discovery/fallback test). Actual environment: DISPLAY2 primary 1920x1080 at (0,0), DPI 96; DISPLAY1 secondary 1920x1080 at (-1920,0), DPI 96. Companion resolver picked a distinct screen; physical movement, mixed-DPI and unplug tests remain manual.
- Self-contained win-x64 portable `dist/ConsoleOS-Portable-win-x64/ConsoleOS.exe` (187,738,868 bytes) and `dist/ConsoleOS-Installer-win-x64/ConsoleOS.Setup.exe` (161,894,407 bytes) published; matching portable EXE staged in the installer `payload/` folder.
- Release and published single-file EXE hidden `--smoke-test` exited 0. The WPF MainWindow/resources were constructed and measured without showing a window or playing boot audio, with isolated local test data. This does not verify visual animations, physical controller operation, or installation on a live desktop.
- No code-signing certificate was supplied; distributed binaries are unsigned. No programs were installed, no startup or display settings changed, and no GitHub repository was published. Next: manual hardware checklist and review before public release.

## User feedback pass — 2026-12-28
- Continued the newer Codex workspace copy, compared both source trees against the Gemini scratch original (47 identical files, 26 modified files, no original source/test file missing; new Codex files retained). Original directory untouched.
- Virtual keyboard: visible Shift key, live lowercase/uppercase labels, LB/RB toggle, Turkish casing (including dotted/dotless I), symbols, masked PIN input preserved. Gamepad confirm inserts the displayed character.
- Home and library cards: one selected card at a time, mouse/keyboard/gamepad focus synchronization, 1.08 render scale with 160ms easing and spacing reserved around cards. Reduced-motion setting disables the animation; card layout dimensions stay unchanged. Generated artwork labels are not repeated over the same image; cached real icons appear with a single text label.
- Separated top navigation from status region, footer hints from scan status, library title from toolbar, and improved wrapping/clipping at narrower sizes. Dark ComboBox templates for settings/profile/quick-panel with contrast, selected-item and focus indications; theme brushes update dynamically.
- Battery: real XInputGetBatteryInformation values (four discrete levels, displayed as estimates), unavailable on wired/unknown devices instead of fabricated percentages; top status refreshes periodically. Live read-only probe returned ERROR_DEVICE_NOT_CONNECTED (1167) in all four XInput slots. Native Sony battery telemetry not verified or fabricated; unknown is shown without a percent.
- Intermediate Release solution build: 0 warnings, 0 errors. Final build/test/publish pending below. No visible windows opened; isolated smoke-test view rendering planned.
- Final Release solution build: 0 warnings, 0 errors; Release automated suite: 13/13 passed, including controller battery decoding and live two-display discovery.
- Published self-contained win-x64 single-file portable (187,751,156 bytes; PE machine 0x8664); hidden published EXE smoke test exited 0 after correcting explicit ComboBox style bindings. Verified Shift input qQ, masked PIN input, 108% card scale/reset with unchanged layout width, and dark dropdown template; keyboard/settings render previews generated. This test did not exercise physical controller buttons or foreground UI on the displays.
- Verified matching SHA-256 for staged portable, dist portable and installer payload: FD5FE03C73E7D74081CCD849B87BBCD8F3B39077664CF6FFD479D10B6EEDE87C. Previous portable retained in artifacts/previous-portable-v1. Setup executable itself was not rebuilt in this feedback pass.
- Manual checks still needed: actual Xbox/Sony battery reading, physical controller Shift/navigation, text overflow across real displays/DPI settings, and perceived animation/popup appearance. Native Sony battery telemetry remains unavailable. No foreground windows were opened to avoid disturbing playback.
- GitHub: created the public ensark00/ConsoleOS repository in the user's authenticated browser. Local source-only commit was created; direct Git push failed because terminal DNS could not resolve github.com. Repository contents/release still need upload. Personal profile/cache data and binaries excluded from tracked sources. Bilingual release notes prepared.

## GitHub public release - 2026-12-28
- GitHub app connected and repository write access verified for ensark00/ConsoleOS. Published 96 source/doc/CI files on main (commit 6deb5c35cc5c81d2683aaece036ce6ba8105ccce), excluding user data, local caches and generated build directories.
- Public repository and bilingual English/Turkish About description, README and release notes verified in the browser. Added Windows/open-source/game-launcher topics.
- GitHub Actions run 52382923543: build-and-test and release-portable jobs both completed successfully. Release v1.0.0 published and verified: https://github.com/ensark00/ConsoleOS/releases/tag/v1.0.0. Assets include ConsoleOS-win-x64-Portable.exe (179 MB) and SHA256SUMS.txt; source zip/tar.gz supplied by GitHub.
- The public binary was built by GitHub Actions from the published source, not uploaded from the local staged EXE. Its checksum is supplied in the release assets. It remains unsigned and hardware/manual limitations above are unchanged.
