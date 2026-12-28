using System.Windows;
using System.Windows.Media.Imaging;
using ConsoleOS.App.Services;
using ConsoleOS.Core.Models;

namespace ConsoleOS.App.Controls;

public partial class AppDetailsModal : System.Windows.Controls.UserControl
{
    private ConsoleRuntime? _runtime;
    private AppEntry? _app;

    public event EventHandler? Updated;
    public event EventHandler<(AppEntry App, DisplayMonitorInfo? Monitor)>? LaunchRequested;

    public AppDetailsModal()
    {
        InitializeComponent();
    }

    public void Open(ConsoleRuntime runtime, AppEntry app)
    {
        _runtime = runtime;
        _app = app;

        TitleText.Text = app.DisplayTitle;
        RenameBox.Text = app.DisplayTitle;
        var last = app.LastLaunchedUtc.HasValue ? app.LastLaunchedUtc.Value.ToLocalTime().ToString("g") : runtime.L.T("Home.NeverUsed");
        MetaText.Text = $"{app.Source} • {app.Category} • {runtime.L.T("Home.LastUsed")}: {last} • Launches: {app.LaunchCount}";
        PathText.Text = !string.IsNullOrWhiteSpace(app.ExecutablePath) ? app.ExecutablePath : (app.LaunchUri ?? app.AppUserModelId ?? string.Empty);

        PinBtn.Content = app.IsPinned ? runtime.L.T("Home.Unpin") : runtime.L.T("Home.Pin");
        FavBtn.Content = app.IsFavorite ? $"★ {runtime.L.T("Home.Favorite")}" : runtime.L.T("Home.Favorite");

        var hasMulti = runtime.Displays.GetMonitors().Count > 1;
        OpenOtherBtn.Visibility = hasMulti ? Visibility.Visible : Visibility.Collapsed;
        SetDefaultBtn.Visibility = hasMulti ? Visibility.Visible : Visibility.Collapsed;

        CoverPreview.Source = !string.IsNullOrWhiteSpace(app.EffectiveCoverPath) && File.Exists(app.EffectiveCoverPath)
            ? new BitmapImage(new Uri(app.EffectiveCoverPath))
            : null;

        Visibility = Visibility.Visible;
    }

    private AppUserOverride GetOrCreateOverride()
    {
        if (!_runtime!.Settings.AppOverrides.TryGetValue(_app!.Id, out var ov))
        {
            ov = new AppUserOverride { AppId = _app.Id };
            _runtime.Settings.AppOverrides[_app.Id] = ov;
        }
        return ov;
    }

    private void OnSaveRename(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _app is null) return;
        var ov = GetOrCreateOverride();
        ov.CustomTitle = string.IsNullOrWhiteSpace(RenameBox.Text) ? null : RenameBox.Text.Trim();
        _runtime.SaveSettings();
        _runtime.Library.ReapplyProfileState();
        TitleText.Text = _app.DisplayTitle;
        Updated?.Invoke(this, EventArgs.Empty);
    }

    private void OnPickCover(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _app is null) return;
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Images (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp"
        };
        if (dlg.ShowDialog() == true)
        {
            var ov = GetOrCreateOverride();
            ov.CustomCoverPath = dlg.FileName;
            _runtime.SaveSettings();
            _runtime.Library.ReapplyProfileState();
            CoverPreview.Source = new BitmapImage(new Uri(dlg.FileName));
            Updated?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnTogglePin(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _app is null) return;
        _runtime.Profiles.TogglePinned(_app.Id);
        _runtime.Library.ReapplyProfileState();
        PinBtn.Content = _app.IsPinned ? _runtime.L.T("Home.Unpin") : _runtime.L.T("Home.Pin");
        Updated?.Invoke(this, EventArgs.Empty);
    }

    private void OnToggleFavorite(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _app is null) return;
        _runtime.Profiles.ToggleFavorite(_app.Id);
        _runtime.Library.ReapplyProfileState();
        FavBtn.Content = _app.IsFavorite ? $"★ {_runtime.L.T("Home.Favorite")}" : _runtime.L.T("Home.Favorite");
        Updated?.Invoke(this, EventArgs.Empty);
    }

    private void OnHideApp(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _app is null) return;
        var ov = GetOrCreateOverride();
        ov.IsHidden = true;
        _runtime.SaveSettings();
        _runtime.Library.ReapplyProfileState();
        Visibility = Visibility.Collapsed;
        Updated?.Invoke(this, EventArgs.Empty);
    }

    private void OnLaunchThis(object sender, RoutedEventArgs e)
    {
        if (_app is null) return;
        Visibility = Visibility.Collapsed;
        LaunchRequested?.Invoke(this, (_app, null));
    }

    private void OnOpenThisScreen(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _app is null) return;
        var mon = _runtime.Displays.ResolveConsoleMonitor(_runtime.Settings.PreferredConsoleMonitorDevice);
        Visibility = Visibility.Collapsed;
        LaunchRequested?.Invoke(this, (_app, mon));
    }

    private void OnOpenOtherScreen(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _app is null) return;
        var consoleMon = _runtime.Displays.ResolveConsoleMonitor(_runtime.Settings.PreferredConsoleMonitorDevice);
        var other = _runtime.Displays.ResolveCompanionMonitor(_runtime.Settings.CompanionMonitorDevice, consoleMon);
        Visibility = Visibility.Collapsed;
        LaunchRequested?.Invoke(this, (_app, other));
    }

    private void OnSetDefaultScreen(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _app is null) return;
        var consoleMon = _runtime.Displays.ResolveConsoleMonitor(_runtime.Settings.PreferredConsoleMonitorDevice);
        var other = _runtime.Displays.ResolveCompanionMonitor(_runtime.Settings.CompanionMonitorDevice, consoleMon);
        var ov = GetOrCreateOverride();
        ov.PreferredMonitorDeviceName = string.Equals(ov.PreferredMonitorDeviceName, other?.DeviceName, StringComparison.OrdinalIgnoreCase)
            ? consoleMon.DeviceName
            : other?.DeviceName;
        _runtime.SaveSettings();
        _runtime.Library.ReapplyProfileState();
        _runtime.Notifications.Push("Display Preference", $"Default display set to {ov.PreferredMonitorDeviceName}", NotificationKind.Info);
    }

    private void OnClose(object sender, RoutedEventArgs e) => Visibility = Visibility.Collapsed;
}
