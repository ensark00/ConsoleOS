using ConsoleOS.Core.Models;

namespace ConsoleOS.Core.Interfaces;

public interface IAppDiscoveryProvider
{
    string ProviderName { get; }
    Task<IReadOnlyList<AppEntry>> DiscoverAsync(CancellationToken cancellationToken);
}

public interface ILibraryService
{
    event EventHandler? LibraryUpdated;
    IReadOnlyList<AppEntry> Apps { get; }
    bool IsScanning { get; }
    Task RefreshLibraryAsync(CancellationToken cancellationToken = default);
    void StartWatchers();
    void StopWatchers();
    Task LaunchAppAsync(AppEntry app, DisplayMonitorInfo? targetMonitor = null);
}

public interface IIconCacheService
{
    Task<string?> EnsureIconCachedAsync(AppEntry app, CancellationToken cancellationToken = default);
    Task<string?> EnsureCoverOrGeneratedCardAsync(AppEntry app, bool allowOnlineArtwork, CancellationToken cancellationToken = default);
    Task<string?> ExtractWindowIconAsync(string? executablePath, string key, CancellationToken cancellationToken = default);
}

public interface IWindowManagerService
{
    IReadOnlyList<RunningWindowInfo> GetRunningWindows(nint excludeHandle);
    bool SwitchToWindow(nint handle);
    bool MinimizeWindow(nint handle);
    bool MaximizeOrRestoreWindow(nint handle);
    bool CloseWindow(nint handle);
    bool MoveWindowToMonitor(nint handle, DisplayMonitorInfo monitor);
    nint GetForegroundWindowHandle();
    bool IsGameOrExternalFullscreenForeground(nint selfHandle);
}

public interface IDisplayService
{
    event EventHandler? DisplaysChanged;
    IReadOnlyList<DisplayMonitorInfo> GetMonitors();
    DisplayMonitorInfo GetPrimaryMonitor();
    DisplayMonitorInfo ResolveConsoleMonitor(string? preferredDeviceName);
    DisplayMonitorInfo? ResolveCompanionMonitor(string? preferredDeviceName, DisplayMonitorInfo consoleMonitor);
}

public interface IAudioService
{
    int GetMasterVolumePercent();
    void SetMasterVolumePercent(int percent);
    bool IsMasterMuted();
    void SetMasterMuted(bool muted);
    bool IsMicrophoneMuted();
    void SetMicrophoneMuted(bool muted);
    IReadOnlyList<AudioDeviceInfo> GetOutputDevices();
    bool TrySetDefaultOutputDevice(string deviceId);
    void SendMediaPlayPause();
    void SendMediaNext();
    void SendMediaPrevious();
}

public interface ISystemControlService
{
    NetworkStatusInfo GetNetworkStatus();
    SystemMetrics GetSystemMetrics();
    IReadOnlyList<ActiveDownloadInfo> GetActiveDownloads();
    bool IsStartupEnabled();
    void SetStartupEnabled(bool enabled, string executablePath);
    string CaptureScreenshot(DisplayMonitorInfo? monitor = null);
    void OpenWindowsSettings(string uri);
    void ExecutePowerAction(string action);
}

public interface IFileManagerService
{
    IReadOnlyList<KnownFolderInfo> GetKnownFolders();
    Task<(IReadOnlyList<FileItemInfo> Items, string? Error)> ListDirectoryAsync(string path, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FileItemInfo>> SearchDirectoryAsync(string rootPath, string query, int maxResults = 200, CancellationToken cancellationToken = default);
    Task<(bool Success, string? Error)> CopyItemsAsync(IEnumerable<string> sourcePaths, string destinationDirectory, CancellationToken cancellationToken = default);
    Task<(bool Success, string? Error)> MoveItemsAsync(IEnumerable<string> sourcePaths, string destinationDirectory, CancellationToken cancellationToken = default);
    (bool Success, string? Error) RenameItem(string path, string newName);
    (bool Success, string? Error) CreateDirectory(string parentPath, string folderName);
    (bool Success, string? Error) DeleteToRecycleBin(IEnumerable<string> paths);
    (bool Success, string? Error) OpenWithDefaultApp(string path);
}

public interface IControllerService : IDisposable
{
    event EventHandler<ControllerAction>? ActionTriggered;
    event EventHandler<ControllerDeviceInfo>? DeviceConnected;
    event EventHandler<ControllerDeviceInfo>? DeviceDisconnected;
    event EventHandler<ControllerSnapshot>? SnapshotUpdated;

    ControllerSnapshot CurrentSnapshot { get; }
    bool IsVirtualMouseActive { get; set; }
    bool IsPausedForExternalGame { get; set; }
    void Start(ControllerPreferences preferences);
    void UpdatePreferences(ControllerPreferences preferences);
    void Vibrate(int slotIndex, double leftMotor, double rightMotor, int durationMs);
}
