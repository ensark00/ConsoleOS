# Hardware Verification Checklist (Controller & Multi-Monitor)

Features requiring physical hardware cannot be exercised in automated headless builds and should be verified on a live Windows PC:

## 1. Controllers
- [ ] **Xbox Controller (USB / Wireless / Bluetooth)**:
  - Verify D-pad & Left Analog Stick navigation across Home, Games, Apps, Files, Media, Settings, and Virtual Keyboard.
  - Verify Xbox glyphs (`A/B/X/Y/LB/RB`) appear automatically.
  - Verify deadzone slider eliminates stick drift.
  - Verify rumble test in Settings triggers motor feedback.
  - Unplug/turn off controller and verify disconnect toast appears; reconnect and verify recovery.
- [ ] **Sony DualSense / DualShock 4 (USB / Bluetooth)**:
  - Verify Raw Input HID detection switches glyph hints to `Cross/Circle/Square/Triangle/L1/R1`.
  - Verify native USB and Bluetooth button/stick actions without a wrapper; then separately verify compatibility with any XInput wrapper. Test disconnect and reconnect.
- [ ] **Game Input Isolation**:
  - Launch a full game; confirm D-pad/stick inputs inside the game do NOT move ConsoleOS menus behind it.
  - Press `LB + RB + Start` (or `Ctrl+Shift+Space`, if registered) to open Quick Control Center.
- [ ] **Virtual Mouse Mode**:
  - Press `R3` (or toggle in Quick Control Center) and verify Left Stick moves Windows cursor and `A`/`Cross` clicks inside non-controller apps (e.g., browser).

## 2. Multi-Monitor & Display Scaling
- [ ] Connect 2+ monitors with mixed resolutions/DPI (e.g., 1080p 100% + 4K 150% or portrait secondary).
- [ ] Test **Mode A (Console Mode)**: ConsoleOS fullscreen on chosen monitor; second monitor remains usable Windows desktop.
- [ ] Test **Mode B (Extended Console Mode)**: `CompanionWindow` opens fullscreen on secondary monitor displaying live telemetry, running apps, pinned items, and media controls.
- [ ] Test **Mode C (Multi-Screen Mode)**: Use card menu ("Open on Other Screen" / "Set Default Screen") and confirm launched app window moves cleanly to target monitor.
- [ ] Disconnect ConsoleOS's active monitor while running and verify ConsoleOS relocates automatically onto the remaining visible monitor.
- [ ] Test profile creation (name, avatar, PIN), masked keyboard, Start to submit the keyboard, PIN verification and profile switching using only gamepad.
- [ ] File manager: Left = sidebar, Right = toolbar, Back = list; verify new folder, rename, copy, paste with test data.
- [ ] Verify a held global chord opens the panel once and held mouse button is released when the controller disconnects.
- [ ] Verify installer in an empty disposable folder; confirm files outside the install manifest survive uninstall.


