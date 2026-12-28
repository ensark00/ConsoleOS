using System.Windows;
using System.Windows.Controls;
using ConsoleOS.App.Services;
using ConsoleOS.Core.Models;
using Button = System.Windows.Controls.Button;

namespace ConsoleOS.App.Controls;

public partial class QuickControlOverlay : System.Windows.Controls.UserControl
{
    public sealed class RunningWindowVm
    {
        public RunningWindowInfo Info { get; init; } = null!;
        public string Title => $"{Info.Title} ({Info.ProcessName})";
        public string StatusBadge => !Info.IsResponding ? "Not Responding" : Info.IsMinimized ? "Minimized" : "Active";
    }

    private ConsoleRuntime? _runtime;
    private nint _selfHandle;
    private bool _loading;
    private string? _pendingPowerAction;

    public event EventHandler? ClosedRequested;
    public event EventHandler? NavigateHomeRequested;
    public event EventHandler? NavigateSettingsRequested;
    public event EventHandler? SwitchProfileRequested;
    public event EventHandler? SwitchDesktopRequested;
    public event EventHandler? CompanionToggled;
    public event EventHandler<DisplayMonitorInfo>? DisplaySelected;

    public QuickControlOverlay()
    {
        InitializeComponent();
    }

    public void Open(ConsoleRuntime runtime, nint selfHandle)
    {
        _runtime = runtime;
        _selfHandle = selfHandle;
        _loading = true;
        try
        {
            TitleText.Text = runtime.L.T("Quick.Title");
            OverlayLimitationNote.Text = runtime.L.T("Quick.OverlayNote");

            var dev = runtime.Controller.CurrentSnapshot.PrimaryDevice;
            ControllerInfoText.Text = dev is null
                ? "Controller: None (Keyboard/Mouse)"
                : $"{dev.Name}{(dev.BatteryPercent.HasValue ? $" ({ControllerBattery.Format(dev)})" : "")}";

            MouseModeBtn.Content = runtime.Controller.IsVirtualMouseActive ? "🖱 Sanal Fare: Açık" : "🖱 Sanal Fare: Kapalı";
            MicBtn.Content = runtime.Audio.IsMicrophoneMuted() ? "🎙 Mikrofon: Kapalı" : "🎙 Mikrofon: Açık";
            DndBtn.Content = runtime.Settings.DoNotDisturb ? "🔕 Rahatsız Etme: Açık" : "🔔 Bildirimler: Açık";

            VolumeSlider.Value = runtime.Audio.GetMasterVolumePercent();
            VolumePercentText.Text = $"{(int)VolumeSlider.Value}%";

            var devices = runtime.Audio.GetOutputDevices();
            AudioDeviceCombo.ItemsSource = devices;
            AudioDeviceCombo.SelectedItem = devices.FirstOrDefault(d => d.IsDefault);

            var net = runtime.SystemControl.GetNetworkStatus();
            NetworkStatusText.Text = net.IsConnected
                ? $"{net.ConnectionType}: {net.AdapterName} ({net.IPv4Address})"
                : "Offline";

            var monitors = runtime.Displays.GetMonitors();
            DisplayCombo.ItemsSource = monitors;
            DisplayCombo.SelectedItem = runtime.Displays.ResolveConsoleMonitor(runtime.Settings.PreferredConsoleMonitorDevice);

            RefreshRunningWindows();
            PowerConfirmBanner.Visibility = Visibility.Collapsed;
            Visibility = Visibility.Visible;
        }
        finally
        {
            _loading = false;
        }
    }

    public void RefreshRunningWindows()
    {
        if (_runtime is null) return;
        var list = _runtime.WindowManager.GetRunningWindows(_selfHandle)
            .Select(w => new RunningWindowVm { Info = w }).ToList();
        RunningAppsList.ItemsSource = list;
        NoRunningText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        ClosedRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnHomeClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        NavigateHomeRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnSwitchProfileClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        SwitchProfileRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        NavigateSettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnDesktopClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        SwitchDesktopRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnToggleMouseClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        _runtime.Controller.IsVirtualMouseActive = !_runtime.Controller.IsVirtualMouseActive;
        MouseModeBtn.Content = _runtime.Controller.IsVirtualMouseActive ? "🖱 Sanal Fare: Açık" : "🖱 Sanal Fare: Kapalı";
    }

    private void OnToggleMicClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        bool muted = !_runtime.Audio.IsMicrophoneMuted();
        _runtime.Audio.SetMicrophoneMuted(muted);
        MicBtn.Content = muted ? "🎙 Mikrofon: Kapalı" : "🎙 Mikrofon: Açık";
    }

    private void OnToggleDndClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        _runtime.Settings.DoNotDisturb = !_runtime.Settings.DoNotDisturb;
        _runtime.Notifications.DoNotDisturb = _runtime.Settings.DoNotDisturb;
        _runtime.SaveSettings();
        DndBtn.Content = _runtime.Settings.DoNotDisturb ? "🔕 Rahatsız Etme: Açık" : "🔔 Bildirimler: Açık";
    }

    private void OnScreenshotClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        try
        {
            var file = _runtime.SystemControl.CaptureScreenshot();
            _runtime.Notifications.Push("Screenshot", $"Saved to {file}", NotificationKind.Success);
        }
        catch (Exception ex)
        {
            _runtime.Notifications.Push("Screenshot Error", ex.Message, NotificationKind.Error);
        }
    }

    private void OnToggleCompanionClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        _runtime.Settings.MonitorMode = _runtime.Settings.MonitorMode == MonitorMode.ExtendedCompanion
            ? MonitorMode.ConsoleOnly
            : MonitorMode.ExtendedCompanion;
        _runtime.SaveSettings();
        CompanionToggled?.Invoke(this, EventArgs.Empty);
    }

    private void OnMuteAudioClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        _runtime.Audio.SetMasterMuted(!_runtime.Audio.IsMasterMuted());
    }

    private void OnVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || _runtime is null) return;
        int val = (int)Math.Round(e.NewValue);
        _runtime.Audio.SetMasterVolumePercent(val);
        VolumePercentText.Text = $"{val}%";
    }

    private void OnAudioDeviceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _runtime is null) return;
        if (AudioDeviceCombo.SelectedItem is AudioDeviceInfo dev && !dev.IsDefault)
        {
            if (!_runtime.Audio.TrySetDefaultOutputDevice(dev.Id))
                _runtime.SystemControl.OpenWindowsSettings("ms-settings:sound");
        }
    }

    private void OnMediaPrev(object sender, RoutedEventArgs e) => _runtime?.Audio.SendMediaPrevious();
    private void OnMediaPlayPause(object sender, RoutedEventArgs e) => _runtime?.Audio.SendMediaPlayPause();
    private void OnMediaNext(object sender, RoutedEventArgs e) => _runtime?.Audio.SendMediaNext();

    private void OnDisplaySelected(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _runtime is null) return;
        if (DisplayCombo.SelectedItem is DisplayMonitorInfo mon)
        {
            _runtime.Settings.PreferredConsoleMonitorDevice = mon.DeviceName;
            _runtime.SaveSettings();
            DisplaySelected?.Invoke(this, mon);
        }
    }

    private void OnSwitchWindow(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: RunningWindowVm vm } && _runtime is not null)
        {
            Visibility = Visibility.Collapsed;
            _runtime.WindowManager.SwitchToWindow(vm.Info.Handle);
        }
    }

    private void OnMinimizeWindow(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: RunningWindowVm vm } && _runtime is not null)
        {
            _runtime.WindowManager.MinimizeWindow(vm.Info.Handle);
            RefreshRunningWindows();
        }
    }

    private void OnMaxWindow(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: RunningWindowVm vm } && _runtime is not null)
        {
            _runtime.WindowManager.MaximizeOrRestoreWindow(vm.Info.Handle);
            RefreshRunningWindows();
        }
    }

    private void OnCloseWindow(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: RunningWindowVm vm } && _runtime is not null)
        {
            _runtime.WindowManager.CloseWindow(vm.Info.Handle);
            _ = Task.Delay(300).ContinueWith(_ => Dispatcher.Invoke(RefreshRunningWindows));
        }
    }

    private void OnPowerClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string action }) return;
        _pendingPowerAction = action;
        PowerConfirmText.Text = action switch
        {
            "sleep" => "Bilgisayarı uyku moduna almak istediğinize emin misiniz?",
            "restart" => "Bilgisayarı yeniden başlatmak istediğinize emin misiniz?",
            "shutdown" => "Bilgisayarı kapatmak istediğinize emin misiniz?",
            _ => "Confirm power action?"
        };
        PowerConfirmBanner.Visibility = Visibility.Visible;
    }

    private void OnPowerCancel(object sender, RoutedEventArgs e)
    {
        _pendingPowerAction = null;
        PowerConfirmBanner.Visibility = Visibility.Collapsed;
    }

    private void OnPowerConfirm(object sender, RoutedEventArgs e)
    {
        var act = _pendingPowerAction;
        _pendingPowerAction = null;
        PowerConfirmBanner.Visibility = Visibility.Collapsed;
        if (!string.IsNullOrWhiteSpace(act))
            _runtime?.SystemControl.ExecutePowerAction(act);
    }
}

