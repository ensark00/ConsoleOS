namespace ConsoleOS.Core.Models;

public enum ControllerKind
{
    Unknown,
    Xbox,
    DualSense,
    DualShock4,
    GenericHid
}

public enum ControllerButton
{
    None,
    DPadUp,
    DPadDown,
    DPadLeft,
    DPadRight,
    South,          // Xbox A / PS Cross
    East,           // Xbox B / PS Circle
    West,           // Xbox X / PS Square
    North,          // Xbox Y / PS Triangle
    LeftShoulder,   // LB / L1
    RightShoulder,  // RB / R1
    LeftTrigger,    // LT / L2
    RightTrigger,   // RT / R2
    Start,          // Menu / Options
    Back,           // View / Create
    Guide,          // Xbox / PS button (if exposed by driver)
    LeftStickClick, // L3
    RightStickClick // R3
}

public enum ControllerAction
{
    Up,
    Down,
    Left,
    Right,
    Confirm,
    Back,
    ContextMenu,
    Search,
    TabPrev,
    TabNext,
    QuickPanel,
    MouseToggle,
    VirtualKeyboard
}

public sealed class ControllerDeviceInfo
{
    public int SlotIndex { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ControllerKind Kind { get; set; }
    public bool IsConnected { get; set; }
    public bool IsWireless { get; set; }
    public int? BatteryPercent { get; set; }
    public bool SupportsRumble { get; set; }
}

public sealed class ControllerSnapshot
{
    public List<ControllerDeviceInfo> ConnectedDevices { get; set; } = new();
    public ControllerDeviceInfo? PrimaryDevice => ConnectedDevices.FirstOrDefault(d => d.IsConnected);
    public double LeftStickX { get; set; }
    public double LeftStickY { get; set; }
    public double RightStickX { get; set; }
    public double RightStickY { get; set; }
    public double LeftTrigger { get; set; }
    public double RightTrigger { get; set; }
    public HashSet<ControllerButton> PressedButtons { get; set; } = new();
}
