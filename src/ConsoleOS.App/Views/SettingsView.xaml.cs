using System.Windows;
using System.Windows.Controls;
using ConsoleOS.App.Services;
using ConsoleOS.App.Theming;
using ConsoleOS.Core.Models;

namespace ConsoleOS.App.Views;

public partial class SettingsView : System.Windows.Controls.UserControl
{
    private ConsoleRuntime? _runtime;
    private bool _loading;

    public event EventHandler? DisplayConfigurationChanged;
    public event EventHandler? AppearanceUpdated;

    public SettingsView()
    {
        InitializeComponent();
        ThemeCombo.ItemsSource = Enum.GetValues<ThemeMode>();
        CardSizeCombo.ItemsSource = Enum.GetValues<CardSizeMode>();
        MonitorModeCombo.ItemsSource = Enum.GetValues<MonitorMode>();
        GlyphCombo.ItemsSource = Enum.GetValues<ControllerGlyphStyle>();
        BootModeCombo.ItemsSource = Enum.GetValues<BootAnimationMode>();
        ProfileStartupCombo.ItemsSource = Enum.GetValues<ProfileStartupMode>();
    }

    public void Bind(ConsoleRuntime runtime)
    {
        _runtime = runtime;
        RefreshValues();
    }

    public void RefreshValues()
    {
        if (_runtime is null) return;
        _loading = true;
        try
        {
            var ui = _runtime.Profiles.ActiveProfile?.Ui ?? new UiPreferences();
            var ctrl = _runtime.Profiles.ActiveProfile?.Controller ?? new ControllerPreferences();
            var s = _runtime.Settings;

            LanguageCombo.SelectedIndex = ui.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            ThemeCombo.SelectedItem = ui.Theme;
            CardSizeCombo.SelectedItem = ui.CardSize;
            ReducedMotionCheck.IsChecked = ui.ReducedMotion;
            LowPowerCheck.IsChecked = ui.LowPowerMode;
            Clock24Check.IsChecked = ui.Use24HourClock;
            ScaleSlider.Value = ui.UiScale;
            ScaleValueText.Text = $"{(int)Math.Round(ui.UiScale * 100)}%";
            OnlineArtworkCheck.IsChecked = ui.OnlineArtworkEnabled;

            var monitors = _runtime.Displays.GetMonitors();
            MonitorsSummaryText.Text = string.Join("  |  ", monitors.Select(m => m.SummaryLabel));
            MonitorModeCombo.SelectedItem = s.MonitorMode;
            ConsoleMonitorCombo.ItemsSource = monitors;
            ConsoleMonitorCombo.DisplayMemberPath = nameof(DisplayMonitorInfo.SummaryLabel);
            ConsoleMonitorCombo.SelectedItem = _runtime.Displays.ResolveConsoleMonitor(s.PreferredConsoleMonitorDevice);

            CompanionMonitorCombo.ItemsSource = monitors;
            CompanionMonitorCombo.DisplayMemberPath = nameof(DisplayMonitorInfo.SummaryLabel);
            CompanionMonitorCombo.SelectedItem = monitors.FirstOrDefault(m =>
                string.Equals(m.DeviceName, s.CompanionMonitorDevice, StringComparison.OrdinalIgnoreCase))
                ?? monitors.LastOrDefault();

            GlyphCombo.SelectedItem = ctrl.GlyphStyle;
            DeadzoneSlider.Value = ctrl.Deadzone;
            RepeatSlider.Value = ctrl.RepeatDelayMs;
            VibrationCheck.IsChecked = ctrl.VibrationEnabled;

            BootModeCombo.SelectedItem = s.BootAnimationMode;
            ProfileStartupCombo.SelectedItem = s.ProfileStartupMode;
            StartupSoundCheck.IsChecked = s.StartupSoundEnabled;
            StartWithWindowsCheck.IsChecked = _runtime.SystemControl.IsStartupEnabled();
            StartFullscreenCheck.IsChecked = s.StartFullscreen;
            RememberScreenCheck.IsChecked = s.RememberLastScreen;
            ThrottleGameCheck.IsChecked = s.ThrottleWhenGameRunning;

            var net = _runtime.SystemControl.GetNetworkStatus();
            var metrics = _runtime.SystemControl.GetSystemMetrics();
            SystemSummaryText.Text = $"ConsoleOS v1.0.0 • Network: {net.ConnectionType} ({net.IPv4Address}) • CPU {metrics.CpuUsagePercent}% • RAM {metrics.MemoryUsedGb}/{metrics.MemoryTotalGb} GB";

            var logs = _runtime.Logger.GetRecentEntries().Take(25)
                .Select(l => $"[{l.TimestampUtc:HH:mm:ss}] [{l.Level}] {l.Component}: {l.Message}");
            LogsText.Text = string.Join(Environment.NewLine, logs);
        }
        finally
        {
            _loading = false;
        }
    }

    public void UpdateControllerLive(ControllerSnapshot snap)
    {
        var dev = snap.PrimaryDevice;
        ControllerLiveStatusText.Text = dev is null
            ? "No controller detected (Keyboard & Mouse active)"
            : $"{dev.Name} • Buttons: {string.Join(", ", snap.PressedButtons)} • L({snap.LeftStickX:F2},{snap.LeftStickY:F2})";
    }

    private void OnAppearanceChanged(object sender, SelectionChangedEventArgs e) => SaveAppearance();
    private void OnAppearanceCheckChanged(object sender, RoutedEventArgs e) => SaveAppearance();

    private void OnScaleChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ScaleValueText is not null)
            ScaleValueText.Text = $"{(int)Math.Round(e.NewValue * 100)}%";
        SaveAppearance();
    }

    private void SaveAppearance()
    {
        if (_loading || _runtime?.Profiles.ActiveProfile is null) return;
        var p = _runtime.Profiles.ActiveProfile;
        if (LanguageCombo.SelectedItem is ComboBoxItem { Tag: string lang })
        {
            p.Ui.Language = lang;
            _runtime.L.CurrentLanguage = lang;
        }
        if (ThemeCombo.SelectedItem is ThemeMode theme) p.Ui.Theme = theme;
        if (CardSizeCombo.SelectedItem is CardSizeMode cs) p.Ui.CardSize = cs;
        p.Ui.ReducedMotion = ReducedMotionCheck.IsChecked == true;
        p.Ui.LowPowerMode = LowPowerCheck.IsChecked == true;
        p.Ui.Use24HourClock = Clock24Check.IsChecked == true;
        p.Ui.UiScale = ScaleSlider.Value;
        p.Ui.OnlineArtworkEnabled = OnlineArtworkCheck.IsChecked == true;

        _runtime.Profiles.UpdateProfile(p);
        ThemeManager.Apply(p.Ui);
        AppearanceUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void OnMonitorSettingChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _runtime is null) return;
        if (MonitorModeCombo.SelectedItem is MonitorMode mm) _runtime.Settings.MonitorMode = mm;
        if (ConsoleMonitorCombo.SelectedItem is DisplayMonitorInfo cm) _runtime.Settings.PreferredConsoleMonitorDevice = cm.DeviceName;
        if (CompanionMonitorCombo.SelectedItem is DisplayMonitorInfo comp) _runtime.Settings.CompanionMonitorDevice = comp.DeviceName;
        _runtime.SaveSettings();
        DisplayConfigurationChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnControllerChanged(object sender, SelectionChangedEventArgs e) => SaveController();
    private void OnControllerCheckChanged(object sender, RoutedEventArgs e) => SaveController();
    private void OnControllerSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => SaveController();

    private void SaveController()
    {
        if (_loading || _runtime?.Profiles.ActiveProfile is null) return;
        var p = _runtime.Profiles.ActiveProfile;
        if (GlyphCombo.SelectedItem is ControllerGlyphStyle g) p.Controller.GlyphStyle = g;
        p.Controller.Deadzone = DeadzoneSlider.Value;
        p.Controller.RepeatDelayMs = (int)RepeatSlider.Value;
        p.Controller.VibrationEnabled = VibrationCheck.IsChecked == true;
        _runtime.Profiles.UpdateProfile(p);
        _runtime.Controller.UpdatePreferences(p.Controller);
        AppearanceUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void OnTestRumbleClick(object sender, RoutedEventArgs e)
    {
        _runtime?.Controller.Vibrate(0, 0.7, 0.7, 320);
    }

    private void OnStartupSettingChanged(object sender, SelectionChangedEventArgs e) => SaveStartup();
    private void OnStartupCheckChanged(object sender, RoutedEventArgs e) => SaveStartup();

    private void SaveStartup()
    {
        if (_loading || _runtime is null) return;
        if (BootModeCombo.SelectedItem is BootAnimationMode bm) _runtime.Settings.BootAnimationMode = bm;
        if (ProfileStartupCombo.SelectedItem is ProfileStartupMode pm) _runtime.Settings.ProfileStartupMode = pm;
        _runtime.Settings.StartupSoundEnabled = StartupSoundCheck.IsChecked == true;
        _runtime.Sounds.Enabled = _runtime.Settings.StartupSoundEnabled;
        _runtime.Settings.StartFullscreen = StartFullscreenCheck.IsChecked == true;
        _runtime.Settings.RememberLastScreen = RememberScreenCheck.IsChecked == true;
        _runtime.Settings.ThrottleWhenGameRunning = ThrottleGameCheck.IsChecked == true;
        _runtime.SaveSettings();
        DisplayConfigurationChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnStartWithWindowsChanged(object sender, RoutedEventArgs e)
    {
        if (_loading || _runtime is null) return;
        var exe = Environment.ProcessPath ?? string.Empty;
        _runtime.Settings.StartWithWindows = StartWithWindowsCheck.IsChecked == true;
        _runtime.SystemControl.SetStartupEnabled(_runtime.Settings.StartWithWindows, exe);
        _runtime.SaveSettings();
    }

    private void OnRescanLibraryClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is not null) _ = _runtime.Library.RefreshLibraryAsync();
    }

    private void OnOpenDisplaySettings(object sender, RoutedEventArgs e) => _runtime?.SystemControl.OpenWindowsSettings("ms-settings:display");
    private void OnOpenSoundSettings(object sender, RoutedEventArgs e) => _runtime?.SystemControl.OpenWindowsSettings("ms-settings:sound");
    private void OnOpenNetworkSettings(object sender, RoutedEventArgs e) => _runtime?.SystemControl.OpenWindowsSettings("ms-settings:network");

    private void OnUnhideAllClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        foreach (var ov in _runtime.Settings.AppOverrides.Values)
            ov.IsHidden = false;
        _runtime.SaveSettings();
        _runtime.Library.ReapplyProfileState();
    }
}
