using ConsoleOS.Core.Models;

namespace ConsoleOS.Windows.Input;

/// <summary>Decodes standard Sony USB and Bluetooth controller input reports.</summary>
public static class SonyReportParser
{
    public static ControllerSnapshot? Parse(ReadOnlySpan<byte> report, ControllerKind kind, double deadzone)
    {
        if (report.IsEmpty || kind is not (ControllerKind.DualSense or ControllerKind.DualShock4)) return null;
        bool sense = kind == ControllerKind.DualSense;
        bool full = sense && (report[0] == 0x31 || report.Length >= 64);
        int start = report[0] switch { 0x01 => 1, 0x11 when !sense => 3, 0x31 when sense => 2, _ => -1 };
        if (start < 0 || report.Length < start + (full ? 10 : 9)) return null;
        int faceOffset = start + (full ? 7 : 4);
        byte face = report[faceOffset], shoulder = report[faceOffset + 1], misc = report[faceOffset + 2];
        int triggerOffset = start + (full ? 4 : 7);
        var s = new ControllerSnapshot
        {
            LeftStickX = Axis(report[start], deadzone), LeftStickY = -Axis(report[start + 1], deadzone),
            RightStickX = Axis(report[start + 2], deadzone), RightStickY = -Axis(report[start + 3], deadzone),
            LeftTrigger = report[triggerOffset] / 255.0, RightTrigger = report[triggerOffset + 1] / 255.0
        };
        var b = s.PressedButtons;
        int hat = face & 15;
        if (hat is 0 or 1 or 7) b.Add(ControllerButton.DPadUp);
        if (hat is 1 or 2 or 3) b.Add(ControllerButton.DPadRight);
        if (hat is 3 or 4 or 5) b.Add(ControllerButton.DPadDown);
        if (hat is 5 or 6 or 7) b.Add(ControllerButton.DPadLeft);
        Add(face, 0x10, ControllerButton.West); Add(face, 0x20, ControllerButton.South);
        Add(face, 0x40, ControllerButton.East); Add(face, 0x80, ControllerButton.North);
        Add(shoulder, 1, ControllerButton.LeftShoulder); Add(shoulder, 2, ControllerButton.RightShoulder);
        Add(shoulder, 4, ControllerButton.LeftTrigger); Add(shoulder, 8, ControllerButton.RightTrigger);
        Add(shoulder, 16, ControllerButton.Back); Add(shoulder, 32, ControllerButton.Start);
        Add(shoulder, 64, ControllerButton.LeftStickClick); Add(shoulder, 128, ControllerButton.RightStickClick);
        Add(misc, 1, ControllerButton.Guide);
        return s;
        void Add(byte value, int mask, ControllerButton button) { if ((value & mask) != 0) b.Add(button); }
    }

    private static double Axis(byte value, double deadzone)
    {
        double norm = (value - 128.0) / (value < 128 ? 128 : 127);
        double dz = Math.Clamp(deadzone, 0, .95);
        return Math.Abs(norm) <= dz ? 0 : Math.Sign(norm) * (Math.Abs(norm) - dz) / (1 - dz);
    }
}
