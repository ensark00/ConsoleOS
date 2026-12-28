namespace ConsoleOS.Core.Models;

public sealed class DisplayMonitorInfo
{
    public string DeviceName { get; set; } = string.Empty;
    public string FriendlyName { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public int BoundsX { get; set; }
    public int BoundsY { get; set; }
    public int BoundsWidth { get; set; }
    public int BoundsHeight { get; set; }
    public int WorkX { get; set; }
    public int WorkY { get; set; }
    public int WorkWidth { get; set; }
    public int WorkHeight { get; set; }
    public uint DpiX { get; set; } = 96;
    public uint DpiY { get; set; } = 96;
    public double ScaleFactor => DpiX > 0 ? DpiX / 96.0 : 1.0;
    public int RefreshRateHz { get; set; } = 60;
    public bool IsPortrait => BoundsHeight > BoundsWidth;

    public string SummaryLabel =>
        $"{(IsPrimary ? "[Primary] " : string.Empty)}{FriendlyName} ({BoundsWidth}x{BoundsHeight} @ {RefreshRateHz}Hz, {(int)Math.Round(ScaleFactor * 100)}%)";
}

public sealed class RunningWindowInfo
{
    public nint Handle { get; set; }
    public int ProcessId { get; set; }
    public string ProcessName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public bool IsMinimized { get; set; }
    public bool IsMaximized { get; set; }
    public bool IsResponding { get; set; } = true;
    public string? MonitorDeviceName { get; set; }
    public string? IconCachePath { get; set; }
}

public sealed class FileItemInfo
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public long SizeBytes { get; set; }
    public DateTime ModifiedUtc { get; set; }
    public string Extension { get; set; } = string.Empty;
    public string? ThumbnailPath { get; set; }
    public bool IsHidden { get; set; }
    public bool IsReadOnly { get; set; }
    public string? AccessError { get; set; }
}

public sealed class KnownFolderInfo
{
    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "Folder";
    public bool IsDrive { get; set; }
}

public enum MediaKind
{
    Photo,
    Video,
    Audio
}

public sealed class MediaItemInfo
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Artist { get; set; }
    public string? Album { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public MediaKind Kind { get; set; }
    public long SizeBytes { get; set; }
    public string? ThumbnailPath { get; set; }
    public DateTime LastOpenedUtc { get; set; }
}

public sealed class AudioDeviceInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public sealed class NetworkStatusInfo
{
    public bool IsConnected { get; set; }
    public string ConnectionType { get; set; } = "Offline";
    public string AdapterName { get; set; } = string.Empty;
    public string IPv4Address { get; set; } = string.Empty;
    public long SpeedMbps { get; set; }
}

public sealed class SystemMetrics
{
    public double CpuUsagePercent { get; set; }
    public double MemoryUsedGb { get; set; }
    public double MemoryTotalGb { get; set; }
    public int? BatteryPercent { get; set; }
    public bool IsOnAcPower { get; set; } = true;
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}

public enum NotificationKind
{
    Info,
    Success,
    Warning,
    Error,
    Controller
}

public sealed class NotificationItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Source { get; set; } = "ConsoleOS";
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public bool IsRead { get; set; }
    public NotificationKind Kind { get; set; } = NotificationKind.Info;
}

public enum SearchCategory
{
    Game,
    Application,
    Pinned,
    File,
    Setting
}

public sealed class SearchResultItem
{
    public SearchCategory Category { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string TargetId { get; set; } = string.Empty;
    public string? IconPath { get; set; }
    public double Score { get; set; }
}

public sealed class ActiveDownloadInfo
{
    public string Source { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public sealed class LogEntry
{
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public string Level { get; set; } = "INFO";
    public string Component { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
