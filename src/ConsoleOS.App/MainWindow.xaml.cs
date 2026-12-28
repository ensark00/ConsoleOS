using System.Windows;
using System.Runtime.InteropServices;
using ConsoleOS.App.Controls;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ConsoleOS.App.Services;
using ConsoleOS.App.Theming;
using ConsoleOS.Core.Models;
using Button = System.Windows.Controls.Button;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ConsoleOS.App;

public partial class MainWindow : Window
{
    private readonly ConsoleRuntime _runtime;
    private readonly DispatcherTimer _statusTimer;
    private readonly string[] _tabOrder = { "Home", "Games", "Apps", "Files", "Media", "Settings" };
    private string _activeTab = "Home";
    private nint _hwnd;
    private CompanionWindow? _companionWindow;
    private Action<string>? _keyboardCallback;
    private bool _bootInProgress;
    private bool _watchersRunning;
    private bool _hotkeyRegistered;
    private HwndSource? _source;

    public MainWindow(ConsoleRuntime runtime)
    {
        InitializeComponent();
        _runtime = runtime;

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _statusTimer.Tick += OnStatusTick;

        WireEvents();
    }

    private void WireEvents()
    {
        HomePage.LaunchRequested += (_, app) => LaunchApp(app, null);
        HomePage.LaunchOtherScreenRequested += (_, app) => LaunchOnOtherScreen(app);
        HomePage.DetailsRequested += (_, app) => DetailsModal.Open(_runtime, app);

        GamesPage.LaunchRequested += (_, app) => LaunchApp(app, null);
        GamesPage.DetailsRequested += (_, app) => DetailsModal.Open(_runtime, app);

        AppsPage.LaunchRequested += (_, app) => LaunchApp(app, null);
        AppsPage.DetailsRequested += (_, app) => DetailsModal.Open(_runtime, app);

        DetailsModal.Updated += (_, _) => RefreshLibraryViews();
        DetailsModal.LaunchRequested += (_, pair) => LaunchApp(pair.App, pair.Monitor);

        FilesPage.RequestVirtualKeyboard += (_, initial) => OpenVirtualKeyboard(initial, txt => FilesPage.ApplyKeyboardSearch(txt));
        SearchOverlay.RequestVirtualKeyboard += (_, initial) => OpenVirtualKeyboard(initial, txt => SearchOverlay.ApplyQuery(txt));
        SearchOverlay.ResultActivated += (_, res) => HandleSearchResult(res);

        KeyboardOverlay.Submitted += (_, txt) => { var callback = _keyboardCallback; _keyboardCallback = null; callback?.Invoke(txt); };
        KeyboardOverlay.Cancelled += (_, _) => _keyboardCallback = null;
        ProfileOverlay.OpenKeyboard = (value, secret, callback) => OpenVirtualKeyboard(value, callback, secret);
        FilesPage.OpenKeyboard = OpenControllerKeyboard;

        QuickCenterOverlay.NavigateHomeRequested += (_, _) => SwitchTab("Home");
        QuickCenterOverlay.NavigateSettingsRequested += (_, _) => SwitchTab("Settings");
        QuickCenterOverlay.SwitchProfileRequested += (_, _) => ShowProfileSelector(forceCreate: false);
        QuickCenterOverlay.SwitchDesktopRequested += (_, _) => MinimizeToDesktop();
        QuickCenterOverlay.CompanionToggled += (_, _) => ApplyMonitorConfiguration();
        QuickCenterOverlay.DisplaySelected += (_, mon) => ApplyMonitorConfiguration(mon);

        SettingsPage.DisplayConfigurationChanged += (_, _) => ApplyMonitorConfiguration();
        SettingsPage.AppearanceUpdated += (_, _) => ApplyProfilePreferencesToUi();

        _runtime.Library.LibraryUpdated += (_, _) => Dispatcher.Invoke(RefreshLibraryViews);
        _runtime.Displays.DisplaysChanged += (_, _) => Dispatcher.Invoke(() => ApplyMonitorConfiguration());

        _runtime.Notifications.NotificationAdded += (_, n) => Dispatcher.Invoke(() => ShowToast(n.Title, n.Message));

        _runtime.Controller.ActionTriggered += (_, act) => Dispatcher.Invoke(() => HandleControllerAction(act));
        _runtime.Controller.DeviceConnected += (_, dev) => Dispatcher.Invoke(() =>
        {
            ShowToast(_runtime.L.T("Controller.Connected"), dev.Name);
            UpdateHintsAndBadges();
        });
        _runtime.Controller.DeviceDisconnected += (_, dev) => Dispatcher.Invoke(() =>
        {
            ShowToast(_runtime.L.T("Controller.Disconnected"), dev.Name);
            UpdateHintsAndBadges();
        });
        _runtime.Controller.SnapshotUpdated += (_, snap) => Dispatcher.Invoke(() =>
        {
            if (_activeTab == "Settings")
                SettingsPage.UpdateControllerLive(snap);
        });

        BootOverlay.BootCompleted += (_, _) => Dispatcher.Invoke(OnBootCompleted);
        ProfileOverlay.ProfileSelected += (_, profile) => Dispatcher.Invoke(() => OnProfileActivated(profile));
    }

    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WindowMessage);
        if (!_runtime.Controller.RegisterSonyInput(_hwnd)) _runtime.Logger.Warn("Controllers", "Raw Input registration failed; XInput remains available.");
        _hotkeyRegistered = RegisterHotKey(_hwnd, 0x4711, 0x4006, 0x20); // Ctrl+Shift+Space, no repeat
        ApplyMonitorConfiguration();

        _statusTimer.Start();
        _runtime.Controller.Start(_runtime.Profiles.ActiveProfile?.Controller ?? new ControllerPreferences());

        _bootInProgress = true;
        BootOverlay.Visibility = Visibility.Visible;
        BootOverlay.Focus();
        await BootOverlay.PlayAsync(_runtime);
    }

    private void OnBootCompleted()
    {
        _bootInProgress = false;
        BootOverlay.Visibility = Visibility.Collapsed;

        var mode = _runtime.Settings.ProfileStartupMode;
        var profiles = _runtime.Profiles.Profiles;

        if (profiles.Count == 0)
        {
            ShowProfileSelector(forceCreate: true);
            return;
        }

        if (mode == ProfileStartupMode.AlwaysSelect ||
            (mode == ProfileStartupMode.SkipIfSingle && profiles.Count > 1))
        {
            ShowProfileSelector(forceCreate: false);
            return;
        }

        var last = profiles.OrderByDescending(p => p.LastUsedUtc).First();
        if (last.HasPin)
        {
            ShowProfileSelector(forceCreate: false);
            return;
        }

        _runtime.Profiles.ActivateProfile(last.Id);
        OnProfileActivated(last);
    }

    private void ShowProfileSelector(bool forceCreate)
    {
        ProfileOverlay.Load(_runtime, forceCreate);
        ProfileOverlay.Visibility = Visibility.Visible;
    }

    private void OnProfileActivated(UserProfile profile)
    {
        ProfileOverlay.Visibility = Visibility.Collapsed;
        _runtime.Settings.ActiveProfileId = profile.Id;
        _runtime.SaveSettings();
        _runtime.Controller.UpdatePreferences(profile.Controller);
        _runtime.Library.ReapplyProfileState();

        ApplyProfilePreferencesToUi();
        BindAllViews();

        var initialTab = _runtime.Settings.RememberLastScreen && _tabOrder.Contains(_runtime.Settings.LastScreenKey)
            ? _runtime.Settings.LastScreenKey
            : "Home";
        SwitchTab(initialTab);

        // Background library update after boot & profile load
        if (_runtime.Settings.AutoScanLibrary) { _runtime.Library.StartWatchers(); _watchersRunning = true; }
        _ = _runtime.Library.RefreshLibraryAsync();
    }

    private void BindAllViews()
    {
        HomePage.Bind(_runtime);
        GamesPage.Bind(_runtime, AppCategory.Game);
        AppsPage.Bind(_runtime, AppCategory.Application);
        FilesPage.Bind(_runtime);
        MediaPage.Bind(_runtime);
        SettingsPage.Bind(_runtime);
    }

    private void RefreshLibraryViews()
    {
        HomePage.Refresh();
        GamesPage.Refresh();
        AppsPage.Refresh();
        ScanStatusText.Text = _runtime.Library.IsScanning ? "Scanning library..." : $"{_runtime.Library.Apps.Count(a => !a.IsHidden)} items";
        _companionWindow?.RefreshPanel();
    }

    private void ApplyProfilePreferencesToUi()
    {
        var profile = _runtime.Profiles.ActiveProfile;
        if (profile is null) return;

        _runtime.L.CurrentLanguage = profile.Ui.Language;
        ThemeManager.Apply(profile.Ui);
        UiScaleTransform.ScaleX = profile.Ui.UiScale;
        UiScaleTransform.ScaleY = profile.Ui.UiScale;

        ProfileNameText.Text = profile.Username;
        ProfileInitialsText.Text = new string(profile.Username.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])).ToArray());

        TabHome.Content = _runtime.L.T("Nav.Home");
        TabGames.Content = _runtime.L.T("Nav.Games");
        TabApps.Content = _runtime.L.T("Nav.Apps");
        TabFiles.Content = _runtime.L.T("Nav.Files");
        TabMedia.Content = _runtime.L.T("Nav.Media");
        TabSettings.Content = _runtime.L.T("Nav.Settings");
        SearchTriggerBtn.Content = $"🔍 {_runtime.L.T("Nav.Search")}";
        QuickCenterBtn.Content = $"⚡ {_runtime.L.T("Nav.QuickPanel")}";

        UpdateHintsAndBadges();
    }

    private void ApplyMonitorConfiguration(DisplayMonitorInfo? explicitConsole = null)
    {
        var consoleMon = explicitConsole ?? _runtime.Displays.ResolveConsoleMonitor(_runtime.Settings.PreferredConsoleMonitorDevice);
        ConsoleRuntime.PositionWindowOnMonitor(this, consoleMon, _runtime.Settings.StartFullscreen);

        if (_runtime.Settings.MonitorMode == MonitorMode.ExtendedCompanion)
        {
            var companionMon = _runtime.Displays.ResolveCompanionMonitor(_runtime.Settings.CompanionMonitorDevice, consoleMon);
            if (companionMon is not null)
            {
                if (_companionWindow is null)
                    _companionWindow = new CompanionWindow(_runtime, _hwnd);
                _companionWindow.AttachToMonitor(companionMon);
                if (!_companionWindow.IsVisible) _companionWindow.Show();
                return;
            }
        }

        if (_companionWindow is not null)
        {
            _companionWindow.Close();
            _companionWindow = null;
        }
    }

    private void SwitchTab(string tabKey)
    {
        _activeTab = tabKey;
        _runtime.Settings.LastScreenKey = tabKey;
        _runtime.SaveSettings();

        HomePage.Visibility = tabKey == "Home" ? Visibility.Visible : Visibility.Collapsed;
        GamesPage.Visibility = tabKey == "Games" ? Visibility.Visible : Visibility.Collapsed;
        AppsPage.Visibility = tabKey == "Apps" ? Visibility.Visible : Visibility.Collapsed;
        FilesPage.Visibility = tabKey == "Files" ? Visibility.Visible : Visibility.Collapsed;
        MediaPage.Visibility = tabKey == "Media" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = tabKey == "Settings" ? Visibility.Visible : Visibility.Collapsed;

        var tabButtons = new Dictionary<string, Button>
        {
            ["Home"] = TabHome, ["Games"] = TabGames, ["Apps"] = TabApps,
            ["Files"] = TabFiles, ["Media"] = TabMedia, ["Settings"] = TabSettings
        };
        foreach (var (k, btn) in tabButtons)
            btn.Style = (Style)FindResource(k == tabKey ? "AccentPillButton" : "ConsolePillButton");

        if (tabKey == "Settings") SettingsPage.RefreshValues();
    }

    private async void LaunchApp(AppEntry app, DisplayMonitorInfo? explicitMonitor)
    {
        // Check if already running -> offer return to window
        if (!string.IsNullOrWhiteSpace(app.ExecutablePath))
        {
            var running = _runtime.WindowManager.GetRunningWindows(_hwnd)
                .FirstOrDefault(w => string.Equals(w.ExecutablePath, app.ExecutablePath, StringComparison.OrdinalIgnoreCase));
            if (running is not null)
            {
                if (explicitMonitor is not null) _runtime.WindowManager.MoveWindowToMonitor(running.Handle, explicitMonitor);
                _runtime.WindowManager.SwitchToWindow(running.Handle);
                return;
            }
        }

        DisplayMonitorInfo? targetMon = explicitMonitor;
        if (targetMon is null && _runtime.Settings.MonitorMode == MonitorMode.MultiScreen &&
            !string.IsNullOrWhiteSpace(app.PreferredMonitorDeviceName))
        {
            targetMon = _runtime.Displays.ResolveConsoleMonitor(app.PreferredMonitorDeviceName);
        }

        try
        {
            _runtime.Sounds.PlayConfirm();
            await _runtime.Library.LaunchAppAsync(app, targetMon);
            RefreshLibraryViews();
        }
        catch (Exception ex)
        {
            ShowToast("Launch Failed", ex.Message);
        }
    }

    private void LaunchOnOtherScreen(AppEntry app)
    {
        var consoleMon = _runtime.Displays.ResolveConsoleMonitor(_runtime.Settings.PreferredConsoleMonitorDevice);
        var other = _runtime.Displays.ResolveCompanionMonitor(_runtime.Settings.CompanionMonitorDevice, consoleMon);
        LaunchApp(app, other);
    }

    private void HandleControllerAction(ControllerAction action)
    {
        if (_bootInProgress)
        {
            if (action is ControllerAction.Confirm or ControllerAction.Back)
                BootOverlay.Skip();
            return;
        }

        if (KeyboardOverlay.Visibility == Visibility.Visible)
        {
            KeyboardOverlay.HandleControllerAction(action);
            return;
        }
        if (ProfileOverlay.Visibility == Visibility.Visible)
        {
            ProfileOverlay.HandleControllerAction(action);
            return;
        }
        if (action == ControllerAction.QuickPanel)
        {
            ToggleQuickControlCenter();
            return;
        }
        if (action == ControllerAction.MouseToggle)
        {
            _runtime.Controller.IsVirtualMouseActive = !_runtime.Controller.IsVirtualMouseActive;
            ShowToast("Virtual Mouse", _runtime.Controller.IsVirtualMouseActive ? "Enabled (Left Stick moves cursor, A=Left Click)" : "Disabled");
            return;
        }

        if (SearchOverlay.Visibility == Visibility.Visible)
        {
            SearchOverlay.HandleControllerAction(action);
            return;
        }
        if (QuickCenterOverlay.Visibility == Visibility.Visible)
        {
            if (action == ControllerAction.Back)
                QuickCenterOverlay.Visibility = Visibility.Collapsed;
            else ControllerFocus.Handle(QuickCenterOverlay, action, OpenControllerKeyboard);
            return;
        }
        if (DetailsModal.Visibility == Visibility.Visible)
        {
            if (action == ControllerAction.Back)
                DetailsModal.Visibility = Visibility.Collapsed;
            else ControllerFocus.Handle(DetailsModal, action, OpenControllerKeyboard);
            return;
        }

        if (action == ControllerAction.Search)
        {
            SearchOverlay.Open(_runtime);
            return;
        }

        if (action is ControllerAction.TabPrev or ControllerAction.TabNext)
        {
            int idx = Array.IndexOf(_tabOrder, _activeTab);
            idx = action == ControllerAction.TabNext
                ? (idx + 1) % _tabOrder.Length
                : (idx - 1 + _tabOrder.Length) % _tabOrder.Length;
            _runtime.Sounds.PlayNavTick();
            SwitchTab(_tabOrder[idx]);
            return;
        }

        bool handled = _activeTab switch
        {
            "Home" => HomePage.HandleControllerAction(action),
            "Games" => GamesPage.HandleControllerAction(action),
            "Apps" => AppsPage.HandleControllerAction(action),
            "Files" => FilesPage.HandleControllerAction(action),
            "Media" => MediaPage.HandleControllerAction(action),
            "Settings" => ControllerFocus.Handle(SettingsPage, action, OpenControllerKeyboard),
            _ => false
        };

        if (handled)
        {
            if (action == ControllerAction.Confirm) _runtime.Sounds.PlayConfirm();
            else if (action == ControllerAction.Back) _runtime.Sounds.PlayBack();
            else _runtime.Sounds.PlayNavTick();
        }
    }

    private void ToggleQuickControlCenter()
    {
        if (_bootInProgress || ProfileOverlay.Visibility == Visibility.Visible || KeyboardOverlay.Visibility == Visibility.Visible) return;
        if (QuickCenterOverlay.Visibility == Visibility.Visible)
        {
            QuickCenterOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        // Bring ConsoleOS forward safely if invoked via global chord while in an app
        if (_runtime.WindowManager.GetForegroundWindowHandle() != _hwnd)
            _runtime.WindowManager.SwitchToWindow(_hwnd);

        QuickCenterOverlay.Open(_runtime, _hwnd);
    }

    private void OpenControllerKeyboard(string initialText, bool secret, Action<string> onSubmit) => OpenVirtualKeyboard(initialText, onSubmit, secret);

    private void OpenVirtualKeyboard(string initialText, Action<string> onSubmit, bool secret = false)
    {
        _keyboardCallback = onSubmit;
        KeyboardOverlay.Open(initialText, secret);
    }

    private void HandleSearchResult(SearchResultItem item)
    {
        if (item.Category is SearchCategory.Game or SearchCategory.Application or SearchCategory.Pinned)
        {
            var app = _runtime.Library.Apps.FirstOrDefault(a => a.Id == item.TargetId);
            if (app is not null) LaunchApp(app, null);
        }
        else if (item.Category == SearchCategory.File)
        {
            _runtime.FileManager.OpenWithDefaultApp(item.TargetId);
        }
        else if (item.Category == SearchCategory.Setting)
        {
            SwitchTab("Settings");
        }
    }

    private void MinimizeToDesktop()
    {
        WindowState = WindowState.Minimized;
    }

    private void OnStatusTick(object? sender, EventArgs e)
    {
        UpdateHintsAndBadges();
        var use24 = _runtime.Profiles.ActiveProfile?.Ui.Use24HourClock ?? true;
        ClockText.Text = DateTime.Now.ToString(use24 ? "HH:mm" : "hh:mm tt");

        var net = _runtime.SystemControl.GetNetworkStatus();
        NetworkBadgeText.Text = net.IsConnected ? $"🌐 {net.ConnectionType}" : "🌐 Offline";

        // Isolate controller navigation & throttle background work when an external game/app is foregrounded
        bool externalActive = _runtime.WindowManager.GetForegroundWindowHandle() != _hwnd;
        _runtime.Controller.IsPausedForExternalGame = externalActive;
        _runtime.Controller.IsExternalFullscreen = externalActive && _runtime.WindowManager.IsGameOrExternalFullscreenForeground(_hwnd);

        bool lowPowerOrGame = (_runtime.Profiles.ActiveProfile?.Ui.LowPowerMode ?? false) ||
                              (_runtime.Settings.ThrottleWhenGameRunning && _runtime.WindowManager.IsGameOrExternalFullscreenForeground(_hwnd));
        bool shouldWatch = _runtime.Profiles.ActiveProfile is not null && _runtime.Settings.AutoScanLibrary && !lowPowerOrGame;
        if (shouldWatch != _watchersRunning)
        {
            if (shouldWatch) _runtime.Library.StartWatchers(); else _runtime.Library.StopWatchers();
            _watchersRunning = shouldWatch;
        }
    }

    private void UpdateHintsAndBadges()
    {
        var dev = _runtime.Controller.CurrentSnapshot.PrimaryDevice;
        ControllerBadgeText.Text = dev is null
            ? "🎮 Keyboard/Mouse"
            : $"🎮 {(dev.BatteryPercent.HasValue ? ControllerBattery.Format(dev) : $"{dev.Kind} / --")}";

        var style = _runtime.ResolveGlyphStyle();
        ControllerHintsText.Text = style == ControllerGlyphStyle.PlayStation
            ? "Cross Seç  •  Circle Geri  •  Square Seçenekler  •  Triangle Ara  •  L1 / R1 Sekmeler  •  Options / F12 Kontrol Merkezi"
            : "A Seç  •  B Geri  •  X Seçenekler  •  Y Ara  •  LB / RB Sekmeler  •  Menu / F12 Kontrol Merkezi  •  Ctrl+Shift+Q Çıkış";
    }

    private void ShowToast(string title, string message)
    {
        ToastTitle.Text = title;
        ToastBody.Text = message;
        ToastBanner.Visibility = Visibility.Visible;
        _ = Task.Delay(3200).ContinueWith(_ => Dispatcher.Invoke(() => ToastBanner.Visibility = Visibility.Collapsed));
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string key })
            SwitchTab(key);
    }

    private void OnOpenSearch(object sender, RoutedEventArgs e) => SearchOverlay.Open(_runtime);
    private void OnOpenQuickCenter(object sender, RoutedEventArgs e) => ToggleQuickControlCenter();
    private void OnProfilePillClick(object sender, RoutedEventArgs e) => ShowProfileSelector(forceCreate: false);

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (_bootInProgress && e.Key is Key.Space or Key.Enter or Key.Escape)
        {
            BootOverlay.Skip();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F12 || (e.Key == Key.Space && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)))
        {
            ToggleQuickControlCenter();
            e.Handled = true;
        }
        else if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchOverlay.Open(_runtime);
            e.Handled = true;
        }
        else if (e.Key == Key.Q && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            Close();
            e.Handled = true;
        }
    }

    private nint WindowMessage(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == 0x00FF) _runtime.Controller.ReadSonyInput(lParam);
        else if (msg == 0x00FE && wParam == 2) _runtime.Controller.RemoveSonyInput(lParam);
        else if (msg == 0x0312 && wParam == 0x4711) { ToggleQuickControlCenter(); handled = true; }
        return 0;
    }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint hwnd, int id);

    protected override void OnClosed(EventArgs e)
    {
        _statusTimer.Stop();
        if (_hotkeyRegistered) UnregisterHotKey(_hwnd, 0x4711);
        _source?.RemoveHook(WindowMessage);
        _companionWindow?.Close();
        base.OnClosed(e);
    }
}





