namespace ConsoleOS.Core.Models;

public static class ControllerBattery
{
    // XInput exposes four discrete levels only, and wired/unknown devices have no usable level.
    public static int? EstimatedPercent(byte type, byte level) => type is 2 or 3 ? level switch { 0 => 0, 1 => 33, 2 => 66, 3 => 100, _ => null } : null;
    public static string Format(ControllerDeviceInfo device) => device.BatteryPercent is int percent ? $"~{percent}%" : "Battery unavailable";
}
