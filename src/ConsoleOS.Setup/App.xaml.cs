using System.Windows;

namespace ConsoleOS.Setup;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool uninstallMode = e.Args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase));
        bool silent = e.Args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase));

        if (silent)
        {
            var svc = new SetupEngine();
            if (uninstallMode)
                svc.Uninstall(removeAppData: false);
            else
                svc.Install(SetupEngine.DefaultInstallDir, createStartMenu: true, createDesktop: false, autoStart: false);
            Shutdown(0);
            return;
        }

        var win = new MainWindow(uninstallMode);
        MainWindow = win;
        win.Show();
    }
}
