using System.Runtime.InteropServices;
using ConsoleOS.Core.Models;

namespace ConsoleOS.Windows.Input;

/// <summary>Receives native gamepad reports without suppressing other applications' input.</summary>
public sealed class SonyRawInput
{
    private readonly Dictionary<nint, ControllerSnapshot> _devices = new();
    private readonly object _gate = new();
    public bool Register(nint hwnd) => RegisterRawInputDevices(new[] {
        new Device { Page = 1, Usage = 5, Flags = 0x2100, Target = hwnd },
        new Device { Page = 1, Usage = 4, Flags = 0x2100, Target = hwnd }
    }, 2, (uint)Marshal.SizeOf<Device>());

    public void Remove(nint device) { lock (_gate) _devices.Remove(device); }
    public ControllerSnapshot? Snapshot { get { lock (_gate) return _devices.Values.FirstOrDefault(); } }

    public void Read(nint raw, double deadzone)
    {
        uint size = 0, header = (uint)(8 + 2 * IntPtr.Size);
        if (GetRawInputData(raw, 0x10000003, null, ref size, header) != 0 || size < header + 8 || size > 65536) return;
        var bytes = new byte[size];
        if (GetRawInputData(raw, 0x10000003, bytes, ref size, header) != size || BitConverter.ToUInt32(bytes, 0) != 2) return;
        nint handle = IntPtr.Size == 8 ? new nint(BitConverter.ToInt64(bytes, 8)) : new nint(BitConverter.ToInt32(bytes, 8));
        var info = new byte[32];
        uint infoSize = 32;
        BitConverter.GetBytes(infoSize).CopyTo(info, 0);
        if (GetRawInputDeviceInfo(handle, 0x2000000b, info, ref infoSize) == uint.MaxValue || BitConverter.ToUInt32(info, 8) != 0x054c) return;
        var kind = BitConverter.ToUInt32(info, 12) switch { 0x0ce6 or 0x0df2 => ControllerKind.DualSense, 0x05c4 or 0x09cc => ControllerKind.DualShock4, _ => ControllerKind.Unknown };
        int h = (int)header;
        uint length = BitConverter.ToUInt32(bytes, h), count = BitConverter.ToUInt32(bytes, h + 4);
        if (length == 0 || count == 0 || (ulong)length * count > (ulong)(bytes.Length - h - 8)) return;
        var snap = SonyReportParser.Parse(bytes.AsSpan(h + 8 + (int)((count - 1) * length), (int)length), kind, deadzone);
        if (snap is null) return;
        snap.ConnectedDevices.Add(new ControllerDeviceInfo { DeviceId = $"SONY_{handle}", Kind = kind, Name = kind.ToString(), IsConnected = true, SupportsRumble = false });
        lock (_gate) _devices[handle] = snap;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Device { public ushort Page, Usage; public uint Flags; public nint Target; }
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
    [DllImport("user32.dll")] private static extern uint GetRawInputData(nint raw, uint command, [Out] byte[]? data, ref uint size, uint header);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint GetRawInputDeviceInfo(nint device, uint command, [In, Out] byte[] data, ref uint size);
}
