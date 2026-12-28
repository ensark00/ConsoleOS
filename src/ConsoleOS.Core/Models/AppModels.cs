namespace ConsoleOS.Core.Models;

public enum AppCategory
{
    Game,
    Application,
    Utility,
    System
}

public enum AppSource
{
    Steam,
    EpicGames,
    Gog,
    Xbox,
    MicrosoftStore,
    StartMenu,
    Desktop,
    Win32Registry,
    CustomFolder,
    ManualExe
}

public enum MonitorMode
{
    ConsoleOnly,
    ExtendedCompanion,
    MultiScreen
}

public enum BootAnimationMode
{
    Full,
    Fast,
    None
}

public enum ProfileStartupMode
{
    AlwaysSelect,
    AutoLast,
    SkipIfSingle
}

public enum ControllerGlyphStyle
{
    Auto,
    Xbox,
    PlayStation,
    Keyboard
}

public enum CardSizeMode
{
    Compact,
    Standard,
    Large
}

public enum ThemeMode
{
    MidnightNavy,
    ObsidianDark,
    DeepArctic,
    CrimsonPulse
}

public sealed class AppEntry
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? CustomTitle { get; set; }
    public string ExecutablePath { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public string WorkingDirectory { get; set; } = string.Empty;
    public string? IconSourcePath { get; set; }
    public int IconIndex { get; set; }
    public string? IconCachePath { get; set; }
    public string? CoverCachePath { get; set; }
    public string? CustomCoverPath { get; set; }
    public string? HeroCachePath { get; set; }
    public string? AppUserModelId { get; set; }
    public string? LaunchUri { get; set; }
    public string? ExternalAppId { get; set; }
    public AppCategory Category { get; set; } = AppCategory.Application;
    public AppSource Source { get; set; } = AppSource.Win32Registry;
    public bool IsPinned { get; set; }
    public bool IsFavorite { get; set; }
    public bool IsHidden { get; set; }
    public int SortOrder { get; set; } = 1000;
    public DateTime? LastLaunchedUtc { get; set; }
    public DateTime DiscoveredUtc { get; set; } = DateTime.UtcNow;
    public int LaunchCount { get; set; }
    public string? PreferredMonitorDeviceName { get; set; }

    public string DisplayTitle => string.IsNullOrWhiteSpace(CustomTitle) ? Title : CustomTitle!;
    public string? EffectiveCoverPath =>
        !string.IsNullOrWhiteSpace(CustomCoverPath) ? CustomCoverPath :
        !string.IsNullOrWhiteSpace(CoverCachePath) ? CoverCachePath :
        IconCachePath;
    public string? EffectiveBackdropPath =>
        !string.IsNullOrWhiteSpace(HeroCachePath) ? HeroCachePath : EffectiveCoverPath;
}

public sealed class AppUserOverride
{
    public string AppId { get; set; } = string.Empty;
    public string? CustomTitle { get; set; }
    public string? CustomCoverPath { get; set; }
    public bool IsHidden { get; set; }
    public int SortOrder { get; set; } = 1000;
    public string? PreferredMonitorDeviceName { get; set; }
    public DateTime? LastLaunchedUtc { get; set; }
    public int LaunchCount { get; set; }
}
