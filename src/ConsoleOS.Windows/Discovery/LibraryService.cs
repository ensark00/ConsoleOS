using System.Diagnostics;
using System.IO;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;
using ConsoleOS.Core.Services;
using Timer = System.Threading.Timer;

namespace ConsoleOS.Windows.Discovery;

public sealed class LibraryService : ILibraryService, IDisposable
{
    private readonly IReadOnlyList<IAppDiscoveryProvider> _providers;
    private readonly IIconCacheService _iconCache;
    private readonly SettingsService _settingsService;
    private readonly ProfileService _profileService;
    private readonly IWindowManagerService _windowManager;
    private readonly LoggingService _logger;
    private readonly Func<ConsoleSettings> _settingsAccessor;
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private Timer? _debounceTimer;
    private List<AppEntry> _apps = new();

    public event EventHandler? LibraryUpdated;

    public LibraryService(
        SettingsService settingsService,
        ProfileService profileService,
        IIconCacheService iconCache,
        IWindowManagerService windowManager,
        LoggingService logger,
        Func<ConsoleSettings> settingsAccessor)
    {
        _settingsService = settingsService;
        _profileService = profileService;
        _iconCache = iconCache;
        _windowManager = windowManager;
        _logger = logger;
        _settingsAccessor = settingsAccessor;

        _providers = new IAppDiscoveryProvider[]
        {
            new SteamDiscoveryProvider(),
            new EpicGamesDiscoveryProvider(),
            new GogDiscoveryProvider(),
            new XboxDiscoveryProvider(),
            new MsixStoreDiscoveryProvider(),
            new StartMenuDiscoveryProvider(),
            new DesktopDiscoveryProvider(),
            new InstalledWin32DiscoveryProvider(),
            new CustomFolderDiscoveryProvider(
                () => _settingsAccessor().CustomScanFolders,
                () => _settingsAccessor().ManualExePaths)
        };

        // Load cached apps immediately so UI renders instantaneously at boot.
        _apps = _settingsService.LoadLibraryCache();
        ApplyUserAndProfileState(_apps);
    }

    public IReadOnlyList<AppEntry> Apps
    {
        get
        {
            lock (_apps) return _apps.ToList();
        }
    }

    public bool IsScanning { get; private set; }

    public async Task RefreshLibraryAsync(CancellationToken cancellationToken = default)
    {
        if (!await _refreshLock.WaitAsync(0, cancellationToken))
            return;

        IsScanning = true;
        try
        {
            var settings = _settingsAccessor();
            var tasks = _providers.Select(async p =>
            {
                try
                {
                    return await p.DiscoverAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.Warn("LibraryService", $"Provider {p.ProviderName} failed: {ex.Message}");
                    return Array.Empty<AppEntry>();
                }
            });

            var batches = await Task.WhenAll(tasks);
            var combined = batches.SelectMany(b => b).ToList();
            var merged = DeduplicationService.MergeDuplicates(combined);

            // Preserve prior discovery timestamp & cached artwork paths
            var priorById = _apps.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
            foreach (var app in merged)
            {
                if (priorById.TryGetValue(app.Id, out var prev))
                {
                    app.DiscoveredUtc = prev.DiscoveredUtc;
                    app.IconCachePath ??= prev.IconCachePath;
                    app.CoverCachePath ??= prev.CoverCachePath;
                    app.HeroCachePath ??= prev.HeroCachePath;
                }
            }

            ApplyUserAndProfileState(merged);

            lock (_apps)
            {
                _apps = merged.OrderBy(a => a.SortOrder).ThenBy(a => a.DisplayTitle, StringComparer.OrdinalIgnoreCase).ToList();
            }

            _settingsService.SaveLibraryCache(_apps);
            LibraryUpdated?.Invoke(this, EventArgs.Empty);

            // Cache icons & covers in background batches without blocking UI.
            var onlineArt = _profileService.ActiveProfile?.Ui.OnlineArtworkEnabled ?? false;
            _ = Task.Run(async () =>
            {
                int count = 0;
                foreach (var app in _apps.ToList())
                {
                    if (cancellationToken.IsCancellationRequested) break;
                    await _iconCache.EnsureCoverOrGeneratedCardAsync(app, onlineArt, cancellationToken);
                    if (++count % 15 == 0) LibraryUpdated?.Invoke(this, EventArgs.Empty);
                }
                _settingsService.SaveLibraryCache(_apps);
                LibraryUpdated?.Invoke(this, EventArgs.Empty);
            }, cancellationToken);
        }
        finally
        {
            IsScanning = false;
            _refreshLock.Release();
        }
    }

    public void ReapplyProfileState()
    {
        lock (_apps)
            ApplyUserAndProfileState(_apps);
        LibraryUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void StartWatchers()
    {
        StopWatchers();
        var paths = new List<string>
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        paths.AddRange(_settingsAccessor().CustomScanFolders);

        foreach (var path in paths.Where(p => !string.IsNullOrWhiteSpace(p) && Directory.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var fsw = new FileSystemWatcher(path)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
                };
                fsw.Created += OnFsChanged;
                fsw.Deleted += OnFsChanged;
                fsw.Renamed += OnFsChanged;
                fsw.EnableRaisingEvents = true;
                _watchers.Add(fsw);
            }
            catch { }
        }
    }

    public void StopWatchers()
    {
        foreach (var w in _watchers)
        {
            w.EnableRaisingEvents = false;
            w.Dispose();
        }
        _watchers.Clear();
    }

    public Task LaunchAppAsync(AppEntry app, DisplayMonitorInfo? targetMonitor = null)
    {
        Process? launched = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(app.LaunchUri))
            {
                launched = Process.Start(new ProcessStartInfo(app.LaunchUri) { UseShellExecute = true });
            }
            else if (!string.IsNullOrWhiteSpace(app.AppUserModelId))
            {
                launched = Process.Start(new ProcessStartInfo("explorer.exe", $"shell:AppsFolder\\{app.AppUserModelId}")
                {
                    UseShellExecute = true
                });
            }
            else if (!string.IsNullOrWhiteSpace(app.ExecutablePath))
            {
                var psi = new ProcessStartInfo(app.ExecutablePath)
                {
                    Arguments = app.Arguments ?? string.Empty,
                    WorkingDirectory = !string.IsNullOrWhiteSpace(app.WorkingDirectory) && Directory.Exists(app.WorkingDirectory)
                        ? app.WorkingDirectory
                        : (Path.GetDirectoryName(app.ExecutablePath) ?? string.Empty),
                    UseShellExecute = true
                };
                launched = Process.Start(psi);
            }
        }
        catch (Exception ex)
        {
            _logger.Error("LibraryService", $"Failed to launch {app.DisplayTitle}", ex);
            throw;
        }

        var settings = _settingsAccessor();
        if (!settings.AppOverrides.TryGetValue(app.Id, out var ov))
        {
            ov = new AppUserOverride { AppId = app.Id };
            settings.AppOverrides[app.Id] = ov;
        }
        ov.LastLaunchedUtc = DateTime.UtcNow;
        ov.LaunchCount++;
        app.LastLaunchedUtc = ov.LastLaunchedUtc;
        app.LaunchCount = ov.LaunchCount;
        _settingsService.SaveSettings(settings);
        _profileService.RecordLaunch(app.Id);

        // If a specific monitor was requested (Multi-Screen Mode), wait briefly for the main window and place it there.
        if (targetMonitor is not null && launched is not null)
        {
            _ = Task.Run(async () =>
            {
                for (int i = 0; i < 16; i++)
                {
                    await Task.Delay(350);
                    try
                    {
                        launched.Refresh();
                        if (launched.HasExited) break;
                        if (launched.MainWindowHandle != nint.Zero)
                        {
                            _windowManager.MoveWindowToMonitor(launched.MainWindowHandle, targetMonitor);
                            break;
                        }
                    }
                    catch { break; }
                }
            });
        }
        return Task.CompletedTask;
    }

    private void OnFsChanged(object sender, FileSystemEventArgs e)
    {
        if (!_settingsAccessor().AutoScanLibrary) return;
        _debounceTimer?.Dispose();
        _debounceTimer = new Timer(_ => _ = RefreshLibraryAsync(), null, 3000, Timeout.Infinite);
    }

    private void ApplyUserAndProfileState(List<AppEntry> apps)
    {
        var settings = _settingsAccessor();
        var profile = _profileService.ActiveProfile;

        foreach (var app in apps)
        {
            if (settings.AppOverrides.TryGetValue(app.Id, out var ov))
            {
                app.CustomTitle = ov.CustomTitle;
                app.CustomCoverPath = ov.CustomCoverPath;
                app.IsHidden = ov.IsHidden;
                app.SortOrder = ov.SortOrder;
                app.PreferredMonitorDeviceName = ov.PreferredMonitorDeviceName;
                app.LastLaunchedUtc = ov.LastLaunchedUtc;
                app.LaunchCount = ov.LaunchCount;
            }

            if (profile is not null)
            {
                app.IsPinned = profile.PinnedAppIds.Contains(app.Id, StringComparer.OrdinalIgnoreCase);
                app.IsFavorite = profile.FavoriteAppIds.Contains(app.Id, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    public void Dispose()
    {
        _debounceTimer?.Dispose();
        StopWatchers();
        _refreshLock.Dispose();
    }
}


