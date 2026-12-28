using System.Runtime.InteropServices;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;
using ConsoleOS.Core.Services;

namespace ConsoleOS.Windows.Input;

public sealed class XInputAndHidControllerService : IControllerService
{
    private readonly LoggingService _logger;
    private ControllerPreferences _prefs = new();
    private CancellationTokenSource? _cts;
    private Task? _pollTask;
    private readonly bool[] _wasConnected = new bool[4];
    private readonly Dictionary<ControllerAction, DateTime> _nextRepeatAt = new();
    private readonly HashSet<ControllerButton> _prevButtons = new();
    private bool _chordWasHeld;
    private ControllerDeviceInfo? _lastSony;
    private readonly SonyRawInput _sony = new();
    private bool _leftMouseDown, _rightMouseDown;

    public event EventHandler<ControllerAction>? ActionTriggered;
    public event EventHandler<ControllerDeviceInfo>? DeviceConnected;
    public event EventHandler<ControllerDeviceInfo>? DeviceDisconnected;
    public event EventHandler<ControllerSnapshot>? SnapshotUpdated;

    public ControllerSnapshot CurrentSnapshot { get; private set; } = new();
    public bool IsVirtualMouseActive { get; set; }
    public bool IsPausedForExternalGame { get; set; }
    public bool IsExternalFullscreen { get; set; }
    public bool RegisterSonyInput(nint hwnd) => _sony.Register(hwnd);
    public void ReadSonyInput(nint handle) => _sony.Read(handle, _prefs.Deadzone);
    public void RemoveSonyInput(nint handle) => _sony.Remove(handle);

    public XInputAndHidControllerService(LoggingService logger)
    {
        _logger = logger;
    }

    public void Start(ControllerPreferences preferences)
    {
        _prefs = preferences;
        if (_pollTask is not null) return;

        _cts = new CancellationTokenSource();
        _pollTask = Task.Run(() => PollLoop(_cts.Token), _cts.Token);
    }

    public void UpdatePreferences(ControllerPreferences preferences)
    {
        _prefs = preferences;
    }

    public void Vibrate(int slotIndex, double leftMotor, double rightMotor, int durationMs)
    {
        if (!_prefs.VibrationEnabled || slotIndex < 0 || slotIndex > 3) return;
        try
        {
            var vib = new XINPUT_VIBRATION
            {
                wLeftMotorSpeed = (ushort)(Math.Clamp(leftMotor, 0, 1) * 65535),
                wRightMotorSpeed = (ushort)(Math.Clamp(rightMotor, 0, 1) * 65535)
            };
            XInputSetState((uint)slotIndex, ref vib);

            if (durationMs > 0)
            {
                _ = Task.Delay(durationMs).ContinueWith(_ =>
                {
                    try
                    {
                        var stop = new XINPUT_VIBRATION();
                        XInputSetState((uint)slotIndex, ref stop);
                    }
                    catch { }
                });
            }
        }
        catch { }
    }

    private async Task PollLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
var connected = new List<ControllerDeviceInfo>();
                var pressed = new HashSet<ControllerButton>();
                double lx = 0, ly = 0, rx = 0, ry = 0, lt = 0, rt = 0;

                for (uint i = 0; i < 4; i++)
                {
                    uint res = XInputGetState(i, out var state);
                    bool isConn = res == 0;
                    if (isConn != _wasConnected[i])
                    {
                        _wasConnected[i] = isConn;
                        var info = BuildDeviceInfo((int)i, isConn);
                        if (isConn)
                        {
                            DeviceConnected?.Invoke(this, info);
                            if (_prefs.VibrationEnabled) Vibrate((int)i, 0.25, 0.35, 110);
                        }
                        else
                        {
                            DeviceDisconnected?.Invoke(this, info);
                        }
                    }

                    if (isConn)
                    {
                        connected.Add(BuildDeviceInfo((int)i, true));
                        if (connected.Count == 1)
                        {
                            lx = NormalizeAxis(state.Gamepad.sThumbLX, _prefs.Deadzone);
                            ly = NormalizeAxis(state.Gamepad.sThumbLY, _prefs.Deadzone);
                            rx = NormalizeAxis(state.Gamepad.sThumbRX, _prefs.Deadzone);
                            ry = NormalizeAxis(state.Gamepad.sThumbRY, _prefs.Deadzone);
                            lt = state.Gamepad.bLeftTrigger / 255.0;
                            rt = state.Gamepad.bRightTrigger / 255.0;
                            ExtractXInputButtons(state.Gamepad, pressed);
                        }
                    }
                }

                var sony = connected.Count == 0 ? _sony.Snapshot : null;
                var sonyDevice = sony?.PrimaryDevice;
                if (sonyDevice?.DeviceId != _lastSony?.DeviceId)
                {
                    if (_lastSony is not null) DeviceDisconnected?.Invoke(this, _lastSony);
                    if (sonyDevice is not null) DeviceConnected?.Invoke(this, sonyDevice);
                    _lastSony = sonyDevice;
                }
                if (sony is not null && sonyDevice is not null)
                {
                    connected.Add(sonyDevice);
                    lx = sony.LeftStickX; ly = sony.LeftStickY; rx = sony.RightStickX; ry = sony.RightStickY;
                    lt = sony.LeftTrigger; rt = sony.RightTrigger;
                    pressed.UnionWith(sony.PressedButtons);
                }

                var snapshot = new ControllerSnapshot
                {
                    ConnectedDevices = connected,
                    LeftStickX = lx,
                    LeftStickY = ly,
                    RightStickX = rx,
                    RightStickY = ry,
                    LeftTrigger = lt,
                    RightTrigger = rt,
                    PressedButtons = pressed
                };
                CurrentSnapshot = snapshot;
                SnapshotUpdated?.Invoke(this, snapshot);

                ProcessChordAndNavigation(snapshot);
            }
            catch (Exception ex)
            {
                _logger.Warn("ControllerService", $"Poll iteration error: {ex.Message}");
            }

            await Task.Delay(16, ct);
        }
    }

    private void ProcessChordAndNavigation(ControllerSnapshot snap)
    {
        var now = DateTime.UtcNow;

        // Global Quick Panel Chord (LB + RB + Start or Guide button) works even when a game is foregrounded
        bool chordHeld = (snap.PressedButtons.Contains(ControllerButton.LeftShoulder) &&
                          snap.PressedButtons.Contains(ControllerButton.RightShoulder) &&
                          snap.PressedButtons.Contains(ControllerButton.Start)) ||
                         snap.PressedButtons.Contains(ControllerButton.Guide);

        bool chordEdge = chordHeld && !_chordWasHeld;
        _chordWasHeld = chordHeld;
        if (chordHeld)
        {
            if (chordEdge) ActionTriggered?.Invoke(this, ControllerAction.QuickPanel);
            ReleaseMouseButtons();
            _nextRepeatAt.Clear();
            _prevButtons.Clear();
            foreach (var b in snap.PressedButtons) _prevButtons.Add(b);
            return;
        }

        // Prevent input collisions while user is actively inside an external game/app
        if (IsPausedForExternalGame && (!IsVirtualMouseActive || IsExternalFullscreen))
        {
            ReleaseMouseButtons();
            _nextRepeatAt.Clear();
            _prevButtons.Clear();
            foreach (var b in snap.PressedButtons) _prevButtons.Add(b);
            return;
        }

        // Virtual Mouse Mode (for non-controller desktop apps or user toggle)
        if (IsVirtualMouseActive)
        {
            HandleVirtualMouse(snap);
        }
        else
        {
            ReleaseMouseButtons();
            // Directional from DPad OR Left Analog Stick
            var activeActions = new HashSet<ControllerAction>();
            if (snap.LeftStickY > 0.45) activeActions.Add(ControllerAction.Up);
            if (snap.LeftStickY < -0.45) activeActions.Add(ControllerAction.Down);
            if (snap.LeftStickX < -0.45) activeActions.Add(ControllerAction.Left);
            if (snap.LeftStickX > 0.45) activeActions.Add(ControllerAction.Right);

            foreach (var (action, mappedBtn) in _prefs.ButtonMappings)
            {
                if (action != ControllerAction.MouseToggle && mappedBtn != ControllerButton.None && snap.PressedButtons.Contains(mappedBtn))
                    activeActions.Add(action);
            }

            foreach (var action in activeActions)
            {
                bool isDirectional = action is ControllerAction.Up or ControllerAction.Down or ControllerAction.Left or ControllerAction.Right;
                bool wasPressedBefore = _prefs.ButtonMappings.TryGetValue(action, out var btn) && _prevButtons.Contains(btn);

                if (!isDirectional)
                {
                    if (!wasPressedBefore)
                        ActionTriggered?.Invoke(this, action);
                }
                else
                {
                    if (!_nextRepeatAt.TryGetValue(action, out var nextTime))
                    {
                        ActionTriggered?.Invoke(this, action);
                        _nextRepeatAt[action] = now.AddMilliseconds(_prefs.RepeatDelayMs);
                    }
                    else if (now >= nextTime)
                    {
                        ActionTriggered?.Invoke(this, action);
                        _nextRepeatAt[action] = now.AddMilliseconds(_prefs.RepeatIntervalMs);
                    }
                }
            }

            foreach (var key in _nextRepeatAt.Keys.ToList())
            {
                if (!activeActions.Contains(key))
                    _nextRepeatAt.Remove(key);
            }
        }

        // Always allow toggling virtual mouse via R3 even in mouse mode
        if (_prefs.ButtonMappings.TryGetValue(ControllerAction.MouseToggle, out var mouseBtn) &&
            snap.PressedButtons.Contains(mouseBtn) && !_prevButtons.Contains(mouseBtn))
        {
            ActionTriggered?.Invoke(this, ControllerAction.MouseToggle);
        }

        _prevButtons.Clear();
        foreach (var b in snap.PressedButtons) _prevButtons.Add(b);
    }

    private void HandleVirtualMouse(ControllerSnapshot snap)
    {
        int dx = (int)Math.Round(snap.LeftStickX * _prefs.MouseCursorSpeed);
        int dy = (int)Math.Round(-snap.LeftStickY * _prefs.MouseCursorSpeed);
        if (dx != 0 || dy != 0)
            MoveMouseRelative(dx, dy);

        if (Math.Abs(snap.RightStickY) > 0.35)
            SendMouseWheel((int)(snap.RightStickY * 60));

        bool southNow = snap.PressedButtons.Contains(ControllerButton.South);
        if (southNow != _leftMouseDown) { SendMouseButton(southNow ? 0x0002u : 0x0004u); _leftMouseDown = southNow; }
        bool westNow = snap.PressedButtons.Contains(ControllerButton.West);
        if (westNow != _rightMouseDown) { SendMouseButton(westNow ? 0x0008u : 0x0010u); _rightMouseDown = westNow; }
    }

    private void ReleaseMouseButtons()
    {
        if (_leftMouseDown) { SendMouseButton(0x0004); _leftMouseDown = false; }
        if (_rightMouseDown) { SendMouseButton(0x0010); _rightMouseDown = false; }
    }

    private ControllerDeviceInfo BuildDeviceInfo(int slot, bool connected)
    {
        var kind = ControllerKind.Xbox;
        int? battery = null;
        bool wireless = false;

        if (connected)
        {
            try
            {
                if (XInputGetBatteryInformation((uint)slot, 0, out var bat) == 0)
                {
                    wireless = bat.BatteryType is 2 or 3;
                    battery = ControllerBattery.EstimatedPercent(bat.BatteryType, bat.BatteryLevel);
                }
            }
            catch { }
        }

        return new ControllerDeviceInfo
        {
            SlotIndex = slot,
            DeviceId = $"XINPUT_{slot}",
            Name = $"Xbox Controller #{slot + 1}",
            Kind = kind,
            IsConnected = connected,
            IsWireless = wireless,
            BatteryPercent = battery,
            SupportsRumble = true
        };
    }

    private static double NormalizeAxis(short raw, double deadzone)
    {
        deadzone = Math.Clamp(deadzone, 0, .95);
        double norm = raw < 0 ? raw / 32768.0 : raw / 32767.0;
        if (Math.Abs(norm) < deadzone) return 0;
        var sign = Math.Sign(norm);
        return sign * ((Math.Abs(norm) - deadzone) / (1.0 - deadzone));
    }

    private static void ExtractXInputButtons(XINPUT_GAMEPAD g, HashSet<ControllerButton> set)
    {
        ushort b = g.wButtons;
        if ((b & 0x0001) != 0) set.Add(ControllerButton.DPadUp);
        if ((b & 0x0002) != 0) set.Add(ControllerButton.DPadDown);
        if ((b & 0x0004) != 0) set.Add(ControllerButton.DPadLeft);
        if ((b & 0x0008) != 0) set.Add(ControllerButton.DPadRight);
        if ((b & 0x0010) != 0) set.Add(ControllerButton.Start);
        if ((b & 0x0020) != 0) set.Add(ControllerButton.Back);
        if ((b & 0x0040) != 0) set.Add(ControllerButton.LeftStickClick);
        if ((b & 0x0080) != 0) set.Add(ControllerButton.RightStickClick);
        if ((b & 0x0100) != 0) set.Add(ControllerButton.LeftShoulder);
        if ((b & 0x0200) != 0) set.Add(ControllerButton.RightShoulder);
        if ((b & 0x0400) != 0) set.Add(ControllerButton.Guide);
        if ((b & 0x1000) != 0) set.Add(ControllerButton.South);
        if ((b & 0x2000) != 0) set.Add(ControllerButton.East);
        if ((b & 0x4000) != 0) set.Add(ControllerButton.West);
        if ((b & 0x8000) != 0) set.Add(ControllerButton.North);
        if (g.bLeftTrigger > 120) set.Add(ControllerButton.LeftTrigger);
        if (g.bRightTrigger > 120) set.Add(ControllerButton.RightTrigger);
    }

    private static void MoveMouseRelative(int dx, int dy)
    {
        var input = new INPUT
        {
            type = 0,
            mi = new MOUSEINPUT { dx = dx, dy = dy, dwFlags = 0x0001 }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    private static void SendMouseButton(uint flag)
    {
        var input = new INPUT
        {
            type = 0,
            mi = new MOUSEINPUT { dwFlags = flag }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    private static void SendMouseWheel(int delta)
    {
        var input = new INPUT
        {
            type = 0,
            mi = new MOUSEINPUT { mouseData = unchecked((uint)delta), dwFlags = 0x0800 }
        };
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    public void Dispose()
    {
        ReleaseMouseButtons();
        _cts?.Cancel();
        _cts?.Dispose();
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint dwUserIndex, out XINPUT_STATE pState);

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputSetState(uint dwUserIndex, ref XINPUT_VIBRATION pVibration);

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetBatteryInformation(uint dwUserIndex, byte devType, out XINPUT_BATTERY_INFORMATION pBatteryInformation);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputDeviceList([Out] RAWINPUTDEVICELIST[]? pRawInputDeviceList, ref uint puiNumDevices, uint cbSize);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputDeviceInfo(nint hDevice, uint uiCommand, ref RID_DEVICE_INFO pData, ref uint pcbSize);

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct XINPUT_STATE { public uint dwPacketNumber; public XINPUT_GAMEPAD Gamepad; }

    [StructLayout(LayoutKind.Sequential)]
    private struct XINPUT_GAMEPAD
    {
        public ushort wButtons;
        public byte bLeftTrigger;
        public byte bRightTrigger;
        public short sThumbLX;
        public short sThumbLY;
        public short sThumbRX;
        public short sThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XINPUT_VIBRATION { public ushort wLeftMotorSpeed; public ushort wRightMotorSpeed; }

    [StructLayout(LayoutKind.Sequential)]
    private struct XINPUT_BATTERY_INFORMATION { public byte BatteryType; public byte BatteryLevel; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICELIST { public nint hDevice; public uint dwType; }

    [StructLayout(LayoutKind.Explicit)]
    private struct RID_DEVICE_INFO
    {
        [FieldOffset(0)] public uint cbSize;
        [FieldOffset(4)] public uint dwType;
        [FieldOffset(8)] public RID_DEVICE_INFO_HID hid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RID_DEVICE_INFO_HID
    {
        public uint dwVendorId;
        public uint dwProductId;
        public uint dwVersionNumber;
        public ushort usUsagePage;
        public ushort usUsage;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public nint dwExtraInfo;
    }
}


