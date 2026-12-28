using System.Windows;
using System.Windows.Media;
using ConsoleOS.App.Services;
using ConsoleOS.App.Theming;

namespace ConsoleOS.App;

public partial class App : System.Windows.Application
{
    public static ConsoleRuntime Runtime { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Ensure hardware-accelerated rendering when GPU is available.
        RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.Default;

        // Validate the assembled WPF resources and window controls without showing a
        // window, playing sound, registering startup, or touching the normal profile.
        if (e.Args.Length == 2 && e.Args[0] == "--smoke-test")
        {
            try
            {
                Runtime = new ConsoleRuntime(Path.GetFullPath(e.Args[1]));
                var window = new MainWindow(Runtime);
                window.Measure(new System.Windows.Size(1280, 720));
                window.Arrange(new System.Windows.Rect(0, 0, 1280, 720));
                var keyboard = new Controls.VirtualKeyboardControl();
                string? submitted = null;
                keyboard.Submitted += (_, value) => submitted = value;
                keyboard.Open();
                keyboard.HandleControllerAction(Core.Models.ControllerAction.Confirm);
                keyboard.HandleControllerAction(Core.Models.ControllerAction.TabNext);
                keyboard.HandleControllerAction(Core.Models.ControllerAction.Confirm);
                keyboard.HandleControllerAction(Core.Models.ControllerAction.QuickPanel);
                if (submitted != "qQ") throw new InvalidOperationException("Controller Shift failed: expected qQ");
                keyboard.Open("12", true);
                keyboard.HandleControllerAction(Core.Models.ControllerAction.Confirm);
                keyboard.HandleControllerAction(Core.Models.ControllerAction.QuickPanel);
                if (submitted != "12q") throw new InvalidOperationException("Masked keyboard submission failed");
                var button = new System.Windows.Controls.Button { Width = 200, Height = 250 };
                Controls.CardMotion.SetEnabled(button, false);
                Controls.CardMotion.SetSelected(button, true);
                if (button.RenderTransform is not ScaleTransform selected || selected.ScaleX != 1.08 || button.Width != 200) throw new InvalidOperationException("Card scale/layout regression");
                Controls.CardMotion.SetSelected(button, false);
                if (selected.ScaleX != 1) throw new InvalidOperationException("Card deselection regression");
                var combo = new System.Windows.Controls.ComboBox { Style = (Style)FindResource("ConsoleComboBox") };
                combo.Items.Add("Turkish"); combo.SelectedIndex = 0; combo.Measure(new System.Windows.Size(300, 40)); combo.Arrange(new System.Windows.Rect(0,0,300,40)); combo.ApplyTemplate();
                if (combo.Template?.FindName("PART_Popup", combo) is null) throw new InvalidOperationException("Dark ComboBox template not applied");
                // Render only isolated, synthetic views, never the user's desktop.
                void Capture(FrameworkElement view, string filename, int width, int height)
                {
                    view.Measure(new System.Windows.Size(width, height));
                    view.Arrange(new System.Windows.Rect(0, 0, width, height));
                    view.UpdateLayout();
                    var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(view);
                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                    using var output = File.Create(Path.Combine(e.Args[1], filename));
                    encoder.Save(output);
                }
                keyboard.Open("ConsoleOS");
                keyboard.HandleControllerAction(Core.Models.ControllerAction.TabNext);
                Capture(keyboard, "keyboard-preview.png", 1280, 720);
                var settings = new Views.SettingsView();
                if (settings.FindName("LanguageCombo") is System.Windows.Controls.ComboBox lang) lang.SelectedIndex = 0;
                if (settings.FindName("ThemeCombo") is System.Windows.Controls.ComboBox theme) theme.SelectedIndex = 0;
                Capture(settings, "settings-preview.png", 1280, 720);
                File.WriteAllText(Path.Combine(e.Args[1], "smoke-result.txt"), "PASS: MainWindow measured; controller Shift and masked keyboard, card 108% scale/reset, and dark dropdown template verified without showing a window.");
                Shutdown(0);
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(e.Args[1], "smoke-result.txt"), ex.ToString());
                Shutdown(1);
            }
            return;
        }

        Runtime = new ConsoleRuntime();

        DispatcherUnhandledException += (_, args) =>
        {
            Runtime.Logger.Error("App.Dispatcher", "Unhandled UI exception", args.Exception);
            args.Handled = true;
            System.Windows.MessageBox.Show(
                $"ConsoleOS encountered a recoverable error:\n{args.Exception.Message}\n\nWindows remains fully usable.",
                "ConsoleOS Recovery",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        };

        if (Runtime.Profiles.ActiveProfile is null && Runtime.Profiles.Profiles.Count > 0)
        {
            var last = Runtime.Profiles.Profiles
                .OrderByDescending(p => p.LastUsedUtc)
                .First();
            ThemeManager.Apply(last.Ui);
            Runtime.L.CurrentLanguage = last.Ui.Language;
        }
        else if (Runtime.Profiles.ActiveProfile is not null)
        {
            ThemeManager.Apply(Runtime.Profiles.ActiveProfile.Ui);
            Runtime.L.CurrentLanguage = Runtime.Profiles.ActiveProfile.Ui.Language;
        }

        var main = new MainWindow(Runtime);
        MainWindow = main;
        main.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Runtime?.Dispose();
        base.OnExit(e);
    }
}




