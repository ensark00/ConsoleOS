namespace ConsoleOS.Core.Models;

public sealed class UserProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Username { get; set; } = "Player 1";
    public string AvatarId { get; set; } = "orbit";
    public string? CustomAvatarPath { get; set; }
    public string AccentColorHex { get; set; } = "#2F80FF";
    public string? CustomBackgroundPath { get; set; }
    public string? PinHash { get; set; }
    public string? PinSalt { get; set; }
    public bool HasPin => !string.IsNullOrWhiteSpace(PinHash) && !string.IsNullOrWhiteSpace(PinSalt);
    public List<string> PinnedAppIds { get; set; } = new();
    public List<string> FavoriteAppIds { get; set; } = new();
    public List<string> RecentAppIds { get; set; } = new();
    public List<string> PinnedFolderPaths { get; set; } = new();
    public ControllerPreferences Controller { get; set; } = new();
    public UiPreferences Ui { get; set; } = new();
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastUsedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ControllerPreferences
{
    public ControllerGlyphStyle GlyphStyle { get; set; } = ControllerGlyphStyle.Auto;
    public double Deadzone { get; set; } = 0.24;
    public int RepeatDelayMs { get; set; } = 360;
    public int RepeatIntervalMs { get; set; } = 115;
    public bool VibrationEnabled { get; set; } = true;
    public double MouseCursorSpeed { get; set; } = 14.0;
    public string QuickPanelHotkey { get; set; } = "F12";
    public string QuickPanelChord { get; set; } = "LB+RB+Start";
    public Dictionary<ControllerAction, ControllerButton> ButtonMappings { get; set; } = CreateDefaultMappings();

    public static Dictionary<ControllerAction, ControllerButton> CreateDefaultMappings() => new()
    {
        [ControllerAction.Up] = ControllerButton.DPadUp,
        [ControllerAction.Down] = ControllerButton.DPadDown,
        [ControllerAction.Left] = ControllerButton.DPadLeft,
        [ControllerAction.Right] = ControllerButton.DPadRight,
        [ControllerAction.Confirm] = ControllerButton.South,
        [ControllerAction.Back] = ControllerButton.East,
        [ControllerAction.ContextMenu] = ControllerButton.West,
        [ControllerAction.Search] = ControllerButton.North,
        [ControllerAction.TabPrev] = ControllerButton.LeftShoulder,
        [ControllerAction.TabNext] = ControllerButton.RightShoulder,
        [ControllerAction.QuickPanel] = ControllerButton.Start,
        [ControllerAction.MouseToggle] = ControllerButton.RightStickClick,
        [ControllerAction.VirtualKeyboard] = ControllerButton.Back
    };
}

public sealed class UiPreferences
{
    public string Language { get; set; } = "tr-TR";
    public ThemeMode Theme { get; set; } = ThemeMode.MidnightNavy;
    public string AccentColorHex { get; set; } = "#2F80FF";
    public double AnimationIntensity { get; set; } = 1.0;
    public bool ReducedMotion { get; set; }
    public bool LowPowerMode { get; set; }
    public double UiScale { get; set; } = 1.0;
    public CardSizeMode CardSize { get; set; } = CardSizeMode.Standard;
    public bool Use24HourClock { get; set; } = true;
    public bool OnlineArtworkEnabled { get; set; }
}

public sealed class ConsoleSettings
{
    public string? ActiveProfileId { get; set; }
    public ProfileStartupMode ProfileStartupMode { get; set; } = ProfileStartupMode.AlwaysSelect;
    public BootAnimationMode BootAnimationMode { get; set; } = BootAnimationMode.Full;
    public bool StartupSoundEnabled { get; set; } = true;
    public MonitorMode MonitorMode { get; set; } = MonitorMode.ConsoleOnly;
    public string? PreferredConsoleMonitorDevice { get; set; }
    public string? CompanionMonitorDevice { get; set; }
    public bool StartWithWindows { get; set; }
    public bool StartFullscreen { get; set; } = true;
    public bool RememberLastScreen { get; set; } = true;
    public string LastScreenKey { get; set; } = "Home";
    public bool ReturnToConsoleOnAppExit { get; set; } = true;
    public bool ThrottleWhenGameRunning { get; set; } = true;
    public bool AutoScanLibrary { get; set; } = true;
    public bool DoNotDisturb { get; set; }
    public bool ShowcaseMode { get; set; }
    public List<string> CustomScanFolders { get; set; } = new();
    public List<string> ManualExePaths { get; set; } = new();
    public List<string> MediaFolders { get; set; } = new();
    public List<string> IndexedSearchFolders { get; set; } = new();
    public Dictionary<string, AppUserOverride> AppOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
