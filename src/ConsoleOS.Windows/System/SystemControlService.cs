using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;
using ConsoleOS.Core.Services;
using Microsoft.Win32;

namespace ConsoleOS.Windows.Platform;

public sealed class SystemControlService : ISystemControlService
{
    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "ConsoleOS";
    private readonly LoggingService _logger;
    private ulong _prevIdle, _prevKernel, _prevUser;

    public SystemControlService(LoggingService logger)
    {
        _logger = logger;
        SampleCpuTimes();
    }

    public NetworkStatusInfo GetNetworkStatus()
    {
        try
        {
            var active = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                            n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                            n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .OrderByDescending(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                .ThenByDescending(n => n.Speed)
                .FirstOrDefault();

            if (active is null)
                return new NetworkStatusInfo { IsConnected = false, ConnectionType = "Offline" };

            var ipv4 = active.GetIPProperties().UnicastAddresses
                .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? string.Empty;

            var kind = active.NetworkInterfaceType switch
            {
                NetworkInterfaceType.Wireless80211 => "Wi-Fi",
                NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => "Ethernet",
                _ => active.NetworkInterfaceType.ToString()
            };

            return new NetworkStatusInfo
            {
                IsConnected = true,
                ConnectionType = kind,
                AdapterName = active.Name,
                IPv4Address = ipv4,
                SpeedMbps = active.Speed > 0 ? active.Speed / 1_000_000 : 0
            };
        }
        catch
        {
            return new NetworkStatusInfo { IsConnected = false, ConnectionType = "Offline" };
        }
    }

    public SystemMetrics GetSystemMetrics()
    {
        double cpu = SampleCpuTimes();
        double memUsedGb = 0, memTotalGb = 0;

        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref mem))
        {
            memTotalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            memUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
        }

        int? battery = null;
        bool onAc = true;
        try
        {
            var ps = SystemInformation.PowerStatus;
            onAc = ps.PowerLineStatus == PowerLineStatus.Online;
            if (ps.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery && ps.BatteryLifePercent <= 1.0f)
                battery = (int)Math.Round(ps.BatteryLifePercent * 100);
        }
        catch { }

        return new SystemMetrics
        {
            CpuUsagePercent = Math.Round(cpu, 1),
            MemoryUsedGb = Math.Round(memUsedGb, 1),
            MemoryTotalGb = Math.Round(memTotalGb, 1),
            BatteryPercent = battery,
            IsOnAcPower = onAc,
            TimestampUtc = DateTime.UtcNow
        };
    }

    public IReadOnlyList<ActiveDownloadInfo> GetActiveDownloads()
    {
        var list = new List<ActiveDownloadInfo>();
        try
        {
            using var appsKey = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\Apps");
            if (appsKey is not null)
            {
                foreach (var appId in appsKey.GetSubKeyNames())
                {
                    using var sub = appsKey.OpenSubKey(appId);
                    if (sub is null) continue;
                    var updating = Equals(sub.GetValue("Updating"), 1);
                    if (updating)
                    {
                        var name = sub.GetValue("Name") as string ?? $"Steam App {appId}";
                        list.Add(new ActiveDownloadInfo
                        {
                            Source = "Steam",
                            Title = name,
                            Status = "Updating / Downloading"
                        });
                    }
                }
            }
        }
        catch { }
        return list;
    }

    public bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false);
            return key?.GetValue(RunValueName) is string val && !string.IsNullOrWhiteSpace(val);
        }
        catch
        {
            return false;
        }
    }

    public void SetStartupEnabled(bool enabled, string executablePath)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunRegistryPath, true);
            if (enabled)
                key?.SetValue(RunValueName, $"\"{executablePath}\" --autostart");
            else
                key?.DeleteValue(RunValueName, false);
        }
        catch (Exception ex)
        {
            _logger.Error("SystemControl", "Failed to update Windows startup preference.", ex);
            throw;
        }
    }

    public string CaptureScreenshot(DisplayMonitorInfo? monitor = null)
    {
        var pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var folder = Path.Combine(pics, "ConsoleOS Screenshots");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"ConsoleOS-{DateTime.Now:yyyyMMdd-HHmmss}.png");

        int x = monitor?.BoundsX ?? SystemInformation.VirtualScreen.Left;
        int y = monitor?.BoundsY ?? SystemInformation.VirtualScreen.Top;
        int w = monitor?.BoundsWidth ?? SystemInformation.VirtualScreen.Width;
        int h = monitor?.BoundsHeight ?? SystemInformation.VirtualScreen.Height;

        using var bmp = new Bitmap(Math.Max(1, w), Math.Max(1, h));
        using var g = Graphics.FromImage(bmp);
        g.CopyFromScreen(x, y, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
        bmp.Save(file, ImageFormat.Png);
        return file;
    }

    public void OpenWindowsSettings(string uri)
    {
        Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
    }

    public void ExecutePowerAction(string action)
    {
        switch (action.ToLowerInvariant())
        {
            case "sleep":
                SetSuspendState(false, false, false);
                break;
            case "restart":
                Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 0") { CreateNoWindow = true, UseShellExecute = false });
                break;
            case "shutdown":
                Process.Start(new ProcessStartInfo("shutdown.exe", "/s /t 0") { CreateNoWindow = true, UseShellExecute = false });
                break;
        }
    }

    private double SampleCpuTimes()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
            return 0;

        ulong i = FileTimeToUInt64(idle);
        ulong k = FileTimeToUInt64(kernel);
        ulong u = FileTimeToUInt64(user);

        ulong dIdle = i - _prevIdle;
        ulong dKernel = k - _prevKernel;
        ulong dUser = u - _prevUser;

        _prevIdle = i;
        _prevKernel = k;
        _prevUser = u;

        ulong total = dKernel + dUser;
        if (total == 0) return 0;
        return Math.Clamp((total - dIdle) * 100.0 / total, 0, 100);
    }

    private static ulong FileTimeToUInt64(global::System.Runtime.InteropServices.ComTypes.FILETIME ft)
        => ((ulong)(uint)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(
        out global::System.Runtime.InteropServices.ComTypes.FILETIME lpIdleTime,
        out global::System.Runtime.InteropServices.ComTypes.FILETIME lpKernelTime,
        out global::System.Runtime.InteropServices.ComTypes.FILETIME lpUserTime);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("powrprof.dll")]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }
}
