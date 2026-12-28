using System.Runtime.InteropServices;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;
using Microsoft.Win32;

namespace ConsoleOS.Windows.Platform;

public sealed class DisplayService : IDisplayService, IDisposable
{
    public event EventHandler? DisplaysChanged;

    public DisplayService()
    {
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public IReadOnlyList<DisplayMonitorInfo> GetMonitors()
    {
        var list = new List<DisplayMonitorInfo>();
        int index = 1;

        EnumDisplayMonitors(nint.Zero, nint.Zero, (nint hMonitor, nint _, ref RECT _, nint _) =>
        {
            var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(hMonitor, ref mi))
            {
                uint dpiX = 96, dpiY = 96;
                try { GetDpiForMonitor(hMonitor, 0, out dpiX, out dpiY); } catch { }

                int refresh = 60;
                var devMode = new DEVMODE { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };
                if (EnumDisplaySettings(mi.szDevice, -1 /* ENUM_CURRENT_SETTINGS */, ref devMode) && devMode.dmDisplayFrequency > 1)
                    refresh = (int)devMode.dmDisplayFrequency;

                list.Add(new DisplayMonitorInfo
                {
                    DeviceName = mi.szDevice,
                    FriendlyName = $"Display {index++}",
                    IsPrimary = (mi.dwFlags & 1) != 0,
                    BoundsX = mi.rcMonitor.Left,
                    BoundsY = mi.rcMonitor.Top,
                    BoundsWidth = mi.rcMonitor.Right - mi.rcMonitor.Left,
                    BoundsHeight = mi.rcMonitor.Bottom - mi.rcMonitor.Top,
                    WorkX = mi.rcWork.Left,
                    WorkY = mi.rcWork.Top,
                    WorkWidth = mi.rcWork.Right - mi.rcWork.Left,
                    WorkHeight = mi.rcWork.Bottom - mi.rcWork.Top,
                    DpiX = dpiX,
                    DpiY = dpiY,
                    RefreshRateHz = refresh
                });
            }
            return true;
        }, nint.Zero);

        if (list.Count == 0)
        {
            var primary = System.Windows.Forms.Screen.PrimaryScreen;
            list.Add(new DisplayMonitorInfo
            {
                DeviceName = primary?.DeviceName ?? @"\\.\DISPLAY1",
                FriendlyName = "Display 1",
                IsPrimary = true,
                BoundsX = primary?.Bounds.X ?? 0,
                BoundsY = primary?.Bounds.Y ?? 0,
                BoundsWidth = primary?.Bounds.Width ?? 1920,
                BoundsHeight = primary?.Bounds.Height ?? 1080,
                WorkX = primary?.WorkingArea.X ?? 0,
                WorkY = primary?.WorkingArea.Y ?? 0,
                WorkWidth = primary?.WorkingArea.Width ?? 1920,
                WorkHeight = primary?.WorkingArea.Height ?? 1040,
                RefreshRateHz = 60
            });
        }

        return list.OrderByDescending(m => m.IsPrimary).ThenBy(m => m.BoundsX).ToList();
    }

    public DisplayMonitorInfo GetPrimaryMonitor()
    {
        var monitors = GetMonitors();
        return monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];
    }

    public DisplayMonitorInfo ResolveConsoleMonitor(string? preferredDeviceName)
    {
        var monitors = GetMonitors();
        if (!string.IsNullOrWhiteSpace(preferredDeviceName))
        {
            var match = monitors.FirstOrDefault(m => m.DeviceName.Equals(preferredDeviceName, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }
        return GetPrimaryMonitor();
    }

    public DisplayMonitorInfo? ResolveCompanionMonitor(string? preferredDeviceName, DisplayMonitorInfo consoleMonitor)
    {
        var monitors = GetMonitors();
        if (monitors.Count < 2) return null;

        if (!string.IsNullOrWhiteSpace(preferredDeviceName))
        {
            var match = monitors.FirstOrDefault(m =>
                m.DeviceName.Equals(preferredDeviceName, StringComparison.OrdinalIgnoreCase) &&
                !m.DeviceName.Equals(consoleMonitor.DeviceName, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }

        return monitors.FirstOrDefault(m => !m.DeviceName.Equals(consoleMonitor.DeviceName, StringComparison.OrdinalIgnoreCase));
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        DisplaysChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
    }

    private delegate bool MonitorEnumProc(nint hMonitor, nint hdcMonitor, ref RECT lprcMonitor, nint dwData);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(nint hdc, nint lprcClip, MonitorEnumProc lpfnEnum, nint dwData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint hMonitor, ref MONITORINFOEX lpmi);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
}

