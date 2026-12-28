using System.Windows;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using ConsoleOS.App.Audio;
using ConsoleOS.Core.Interfaces;
using ConsoleOS.Core.Models;
using ConsoleOS.Core.Services;
using ConsoleOS.Windows.Discovery;
using ConsoleOS.Windows.Icons;
using ConsoleOS.Windows.Input;
using ConsoleOS.Windows.Platform;
using ConsoleOS.Windows.Windowing;

namespace ConsoleOS.App.Services;

public sealed class ConsoleRuntime : IDisposable
{
    public LoggingService Logger { get; }
    public SettingsService SettingsService { get; }
    public ConsoleSettings Settings { get; set; }
    public ProfileService Profiles { get; }
    public LocalizationService L { get; }
    public NotificationService Notifications { get; }
    public SearchService Search { get; }
    public MediaLibraryService MediaLibrary { get; }
    public DisplayService Displays { get; }
    public CoreAudioService Audio { get; }
    public WindowManagerService WindowManager { get; }
    public SystemControlService SystemControl { get; }
    public FileManagerService FileManager { get; }
    public IconCacheService IconCache { get; }
    public LibraryService Library { get; }
    public XInputAndHidControllerService Controller { get; }
    public SynthesizedSoundEngine Sounds { get; }

    public MediaItemInfo? CurrentPlayingMedia { get; set; }
    public bool IsMediaPlaying { get; set; }

    public ConsoleRuntime(string? dataRoot = null)
    {
        Logger = new LoggingService(dataRoot);
        SettingsService = new SettingsService(Logger, dataRoot);
        Settings = SettingsService.LoadSettings();
        Profiles = new ProfileService(SettingsService);
        L = new LocalizationService();
        Notifications = new NotificationService { DoNotDisturb = Settings.DoNotDisturb };
        Search = new SearchService();
        MediaLibrary = new MediaLibraryService();
        Displays = new DisplayService();
        Audio = new CoreAudioService();
        WindowManager = new WindowManagerService();
        SystemControl = new SystemControlService(Logger);
        FileManager = new FileManagerService();
        IconCache = new IconCacheService(SettingsService, Logger);
        Library = new LibraryService(SettingsService, Profiles, IconCache, WindowManager, Logger, () => Settings);
        Controller = new XInputAndHidControllerService(Logger);
        Sounds = new SynthesizedSoundEngine { Enabled = Settings.StartupSoundEnabled };
    }

    public void SaveSettings() => SettingsService.SaveSettings(Settings);

    public static void PositionWindowOnMonitor(Window window, DisplayMonitorInfo monitor, bool fullscreen)
    {
        // Native monitor bounds are physical pixels. Dividing a virtual-screen origin
        // by the target monitor DPI is incorrect for mixed-DPI and negative coordinates.
        window.WindowStyle = fullscreen ? WindowStyle.None : WindowStyle.SingleBorderWindow;
        window.ResizeMode = fullscreen ? ResizeMode.NoResize : ResizeMode.CanResize;
        window.WindowState = WindowState.Normal;
        double scale = monitor.ScaleFactor > 0 ? monitor.ScaleFactor : 1.0;
        int width = fullscreen ? monitor.BoundsWidth : Math.Min((int)(1440 * scale), (int)(monitor.WorkWidth * .88));
        int height = fullscreen ? monitor.BoundsHeight : Math.Min((int)(860 * scale), (int)(monitor.WorkHeight * .88));
        int x = fullscreen ? monitor.BoundsX : monitor.WorkX + (monitor.WorkWidth - width) / 2;
        int y = fullscreen ? monitor.BoundsY : monitor.WorkY + (monitor.WorkHeight - height) / 2;
        var hwnd = new WindowInteropHelper(window).EnsureHandle();
        SetWindowPos(hwnd, 0, x, y, width, height, 0x0014); // SWP_NOACTIVATE | SWP_NOZORDER
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);

    public ControllerGlyphStyle ResolveGlyphStyle()
    {
        var pref = Profiles.ActiveProfile?.Controller.GlyphStyle ?? ControllerGlyphStyle.Auto;
        if (pref != ControllerGlyphStyle.Auto) return pref;

        var primary = Controller.CurrentSnapshot.PrimaryDevice;
        if (primary is null) return ControllerGlyphStyle.Xbox;
        return primary.Kind is ControllerKind.DualSense or ControllerKind.DualShock4
            ? ControllerGlyphStyle.PlayStation
            : ControllerGlyphStyle.Xbox;
    }

    public void Dispose()
    {
        Library.Dispose();
        Controller.Dispose();
        Displays.Dispose();
    }
}


