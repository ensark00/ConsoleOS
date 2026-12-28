using System.Diagnostics;
using System.IO;
using System.Windows;

namespace ConsoleOS.Setup;

public partial class MainWindow : Window
{
    private readonly SetupEngine _engine = new();
    private bool _isUninstall;

    public MainWindow(bool uninstallMode)
    {
        InitializeComponent();
        InstallDirBox.Text = SetupEngine.DefaultInstallDir;
        SetMode(uninstallMode);
    }

    private void SetMode(bool uninstall)
    {
        _isUninstall = uninstall;
        InstallPanel.Visibility = uninstall ? Visibility.Collapsed : Visibility.Visible;
        UninstallPanel.Visibility = uninstall ? Visibility.Visible : Visibility.Collapsed;
        PrimaryActionBtn.Content = uninstall ? "Kaldır / Uninstall" : "Kur / Install";
        SwitchModeBtn.Content = uninstall ? "Kurulum Modu" : "Kaldır / Uninstall";
        SubtitleText.Text = uninstall ? "ConsoleOS Kaldırma Sihirbazı" : "Windows Konsol Ortamı Kurulum Sihirbazı";
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Select Install Folder" };
        if (dlg.ShowDialog() == true)
            InstallDirBox.Text = dlg.FolderName;
    }

    private void OnSwitchModeClick(object sender, RoutedEventArgs e) => SetMode(!_isUninstall);

    private void OnPrimaryActionClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_isUninstall)
            {
                _engine.Uninstall(RemoveDataCheck.IsChecked == true);
                StatusText.Text = "ConsoleOS başarıyla kaldırıldı.";
                MessageBox.Show("ConsoleOS kaldırıldı. Kişisel dosyalarınız korundu.", "ConsoleOS Setup", MessageBoxButton.OK, MessageBoxImage.Information);
                Close();
            }
            else
            {
                var dir = InstallDirBox.Text.Trim();
                _engine.Install(dir, StartMenuCheck.IsChecked == true, DesktopCheck.IsChecked == true, AutoStartCheck.IsChecked == true);
                StatusText.Text = "Kurulum tamamlandı!";
                if (LaunchAfterCheck.IsChecked == true)
                {
                    var exe = Path.Combine(dir, "ConsoleOS.exe");
                    if (File.Exists(exe))
                        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                }
                Close();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "ConsoleOS Setup Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
