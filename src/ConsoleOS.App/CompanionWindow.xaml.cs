using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using ConsoleOS.App.Services;
using ConsoleOS.Core.Models;

namespace ConsoleOS.App;

public partial class CompanionWindow : Window
{
    private readonly ConsoleRuntime _runtime;
    private readonly DispatcherTimer _timer;
    private readonly nint _mainHandle;
    private bool _loading;

    public CompanionWindow(ConsoleRuntime runtime, nint mainHandle)
    {
        InitializeComponent();
        ShowActivated = false;
        _runtime = runtime;
        _mainHandle = mainHandle;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => RefreshPanel();
        _timer.Start();
        RefreshPanel();
    }

    public void AttachToMonitor(DisplayMonitorInfo monitor)
    {
        DisplayBadge.Text = monitor.SummaryLabel;
        ConsoleRuntime.PositionWindowOnMonitor(this, monitor, fullscreen: true);
    }

    public void RefreshPanel()
    {
        _loading = true;
        try
        {
            var metrics = _runtime.SystemControl.GetSystemMetrics();
            var net = _runtime.SystemControl.GetNetworkStatus();
            var bat = metrics.BatteryPercent.HasValue ? $" • Battery: {metrics.BatteryPercent}% ({(metrics.IsOnAcPower ? "AC" : "DC")})" : "";
            TelemetryText.Text = $"CPU: {metrics.CpuUsagePercent}% • RAM: {metrics.MemoryUsedGb:F1}/{metrics.MemoryTotalGb:F1} GB{bat}\nNetwork: {net.ConnectionType} {(net.IsConnected ? net.IPv4Address : "")}";

            var ctrl = _runtime.Controller.CurrentSnapshot.PrimaryDevice;
            ControllerText.Text = ctrl is null ? "Controller: None connected" : $"Controller: {ctrl.Name} ({ctrl.Kind})";

            NowPlayingText.Text = _runtime.CurrentPlayingMedia is not null
                ? $"{_runtime.CurrentPlayingMedia.Title} ({(_runtime.IsMediaPlaying ? "Playing" : "Paused")})"
                : "No local ConsoleOS media active (media keys still control system playback)";

            CompanionVolume.Value = _runtime.Audio.GetMasterVolumePercent();

            var dls = _runtime.SystemControl.GetActiveDownloads();
            if (_runtime.Library.IsScanning)
                DownloadsText.Text = "ConsoleOS kütüphanesi arka planda taranıyor...";
            else if (dls.Count > 0)
                DownloadsText.Text = string.Join(Environment.NewLine, dls.Select(d => $"[{d.Source}] {d.Title} — {d.Status}"));
            else
                DownloadsText.Text = "Şu anda erişilebilir aktif indirme algılanmadı.";

            var running = _runtime.WindowManager.GetRunningWindows(_mainHandle);
            RunningList.ItemsSource = running.Select(w => $"{w.Title} ({w.ProcessName})").ToList();

            var pinned = _runtime.Library.Apps.Where(a => a.IsPinned && !a.IsHidden).ToList();
            PinnedList.ItemsSource = pinned;
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnScreenshotClick(object sender, RoutedEventArgs e)
    {
        var path = _runtime.SystemControl.CaptureScreenshot();
        _runtime.Notifications.Push("Screenshot", path, NotificationKind.Success);
    }

    private void OnFocusConsoleClick(object sender, RoutedEventArgs e)
    {
        _runtime.WindowManager.SwitchToWindow(_mainHandle);
    }

    private void OnMediaPrev(object sender, RoutedEventArgs e) => _runtime.Audio.SendMediaPrevious();
    private void OnMediaPlayPause(object sender, RoutedEventArgs e) => _runtime.Audio.SendMediaPlayPause();
    private void OnMediaNext(object sender, RoutedEventArgs e) => _runtime.Audio.SendMediaNext();

    private void OnVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_loading)
            _runtime.Audio.SetMasterVolumePercent((int)Math.Round(e.NewValue));
    }

    private void OnRunningDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var idx = RunningList.SelectedIndex;
        var wins = _runtime.WindowManager.GetRunningWindows(_mainHandle);
        if (idx >= 0 && idx < wins.Count)
            _runtime.WindowManager.SwitchToWindow(wins[idx].Handle);
    }

    private void OnPinnedDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PinnedList.SelectedItem is AppEntry app)
        {
            var consoleMon = _runtime.Displays.ResolveConsoleMonitor(_runtime.Settings.PreferredConsoleMonitorDevice);
            _ = _runtime.Library.LaunchAppAsync(app, consoleMon);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        base.OnClosed(e);
    }
}

