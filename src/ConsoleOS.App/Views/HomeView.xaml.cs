using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using ConsoleOS.App.Services;
using ConsoleOS.App.Controls;
using ConsoleOS.Core.Models;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace ConsoleOS.App.Views;

public partial class HomeView : System.Windows.Controls.UserControl
{
    public sealed class HomeCardVm : CardSelection
    {
        public AppEntry App { get; init; } = null!;
        public string Title => App.DisplayTitle;
        public string Subtitle => App.Source.ToString();
        public string? CoverPath => App.CustomCoverPath ?? (App.CoverCachePath?.EndsWith("_cover.png", StringComparison.OrdinalIgnoreCase) == true ? App.IconCachePath : App.EffectiveCoverPath);
        public double CardWidth { get; init; } = 196;
        public double CardHeight { get; init; } = 256;
        public bool IsRunning { get; init; }
        public Visibility RunningVisibility => IsRunning ? Visibility.Visible : Visibility.Collapsed;
        public Brush FocusBorderBrush { get; set; } = new SolidColorBrush(Color.FromArgb(64, 255, 255, 255));
        public Thickness FocusBorderThickness { get; set; } = new Thickness(1);
    }

    public sealed class HomeSectionVm
    {
        public string SectionTitle { get; init; } = string.Empty;
        public List<HomeCardVm> Items { get; init; } = new();
    }

    private ConsoleRuntime? _runtime;
    private List<HomeSectionVm> _sections = new();
    private int _rowIndex;
    private int _colIndex;
    private AppEntry? _selectedApp;
    private HashSet<string> _runningExePaths = new(StringComparer.OrdinalIgnoreCase);

    public event EventHandler<AppEntry>? DetailsRequested;
    public event EventHandler<AppEntry>? LaunchRequested;
    public event EventHandler<AppEntry>? LaunchOtherScreenRequested;

    public HomeView()
    {
        InitializeComponent();
    }

    public void Bind(ConsoleRuntime runtime)
    {
        _runtime = runtime;
        Refresh();
    }

    public void Refresh()
    {
        if (_runtime is null) return;

        var running = _runtime.WindowManager.GetRunningWindows(nint.Zero);
        _runningExePaths = running
            .Where(w => !string.IsNullOrWhiteSpace(w.ExecutablePath))
            .Select(w => w.ExecutablePath!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var all = _runtime.Library.Apps.Where(a => !a.IsHidden).ToList();
        var (cw, ch) = (_runtime.Profiles.ActiveProfile?.Ui.CardSize ?? CardSizeMode.Standard) switch
        {
            CardSizeMode.Compact => (164.0, 214.0),
            CardSizeMode.Large => (232.0, 304.0),
            _ => (196.0, 256.0)
        };

        HomeCardVm MakeVm(AppEntry a) => new()
        {
            App = a,
            Animate = !(_runtime.Profiles.ActiveProfile?.Ui.ReducedMotion ?? false),
            CardWidth = cw,
            CardHeight = ch,
            IsRunning = !string.IsNullOrWhiteSpace(a.ExecutablePath) && _runningExePaths.Contains(a.ExecutablePath)
        };

        var sections = new List<HomeSectionVm>();
        var byId = all.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
        var recent = (_runtime.Profiles.ActiveProfile?.RecentAppIds ?? new List<string>())
            .Where(byId.ContainsKey).Take(12).Select(id => MakeVm(byId[id])).ToList();
        if (recent.Count > 0)
            sections.Add(new HomeSectionVm { SectionTitle = _runtime.L.T("Home.Continue"), Items = recent });

        var pinned = all.Where(a => a.IsPinned).Select(MakeVm).ToList();
        if (pinned.Count > 0)
            sections.Add(new HomeSectionVm { SectionTitle = _runtime.L.T("Home.Pinned"), Items = pinned });

        var favs = all.Where(a => a.IsFavorite).Select(MakeVm).ToList();
        if (favs.Count > 0)
            sections.Add(new HomeSectionVm { SectionTitle = _runtime.L.T("Home.Favorites"), Items = favs });

        var games = all.Where(a => a.Category == AppCategory.Game).Take(20).Select(MakeVm).ToList();
        if (games.Count > 0)
            sections.Add(new HomeSectionVm { SectionTitle = _runtime.L.T("Nav.Games"), Items = games });

        var library = all.Take(30).Select(MakeVm).ToList();
        if (library.Count > 0)
            sections.Add(new HomeSectionVm { SectionTitle = _runtime.L.T("Home.All"), Items = library });

        _selectedApp = null;
        _sections = sections;
        RowsControl.ItemsSource = _sections;
        EmptyStatePanel.Visibility = all.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var multiScreen = _runtime.Settings.MonitorMode == MonitorMode.MultiScreen && _runtime.Displays.GetMonitors().Count > 1;
        OpenOtherScreenBtn.Visibility = multiScreen ? Visibility.Visible : Visibility.Collapsed;

        if (_sections.Count > 0)
        {
            _rowIndex = Math.Clamp(_rowIndex, 0, _sections.Count - 1);
            _colIndex = Math.Clamp(_colIndex, 0, _sections[_rowIndex].Items.Count - 1);
            SelectCurrentCard();
        }
    }

    public bool HandleControllerAction(ControllerAction action)
    {
        if (_sections.Count == 0) return false;
        switch (action)
        {
            case ControllerAction.Up:
                _rowIndex = Math.Max(0, _rowIndex - 1);
                _colIndex = Math.Clamp(_colIndex, 0, _sections[_rowIndex].Items.Count - 1);
                SelectCurrentCard();
                FocusCurrentCard();
                return true;
            case ControllerAction.Down:
                _rowIndex = Math.Min(_sections.Count - 1, _rowIndex + 1);
                _colIndex = Math.Clamp(_colIndex, 0, _sections[_rowIndex].Items.Count - 1);
                SelectCurrentCard();
                FocusCurrentCard();
                return true;
            case ControllerAction.Left:
                _colIndex = Math.Max(0, _colIndex - 1);
                SelectCurrentCard();
                FocusCurrentCard();
                return true;
            case ControllerAction.Right:
                _colIndex = Math.Min(_sections[_rowIndex].Items.Count - 1, _colIndex + 1);
                SelectCurrentCard();
                FocusCurrentCard();
                return true;
            case ControllerAction.Confirm when _selectedApp is not null:
                LaunchRequested?.Invoke(this, _selectedApp);
                return true;
            case ControllerAction.ContextMenu when _selectedApp is not null:
                DetailsRequested?.Invoke(this, _selectedApp);
                return true;
        }
        return false;
    }

    private void SelectCurrentCard()
    {
        if (_sections.Count == 0) return;
        var current = _sections[_rowIndex].Items[_colIndex];
        foreach (var card in _sections.SelectMany(r => r.Items)) card.IsSelected = ReferenceEquals(card, current);
        SelectApp(current.App);
    }

    private void SelectFromPointer(HomeCardVm vm)
    {
        for (int row = 0; row < _sections.Count; row++)
        {
            int col = _sections[row].Items.IndexOf(vm);
            if (col < 0) continue;
            _rowIndex = row; _colIndex = col; SelectCurrentCard(); return;
        }
    }

    private void FocusCurrentCard()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (RowsControl.ItemContainerGenerator.ContainerFromIndex(_rowIndex) is ContentPresenter rowCp)
            {
                var ic = FindVisualChild<ItemsControl>(rowCp);
                if (ic?.ItemContainerGenerator.ContainerFromIndex(_colIndex) is ContentPresenter cardCp)
                {
                    var btn = FindVisualChild<System.Windows.Controls.Button>(cardCp);
                    btn?.Focus();
                    btn?.BringIntoView();
                }
            }
        });
    }

    private void SelectApp(AppEntry app)
    {
        if (ReferenceEquals(_selectedApp, app)) return;
        _selectedApp = app;
        if (_runtime is null) return;

        SelectedTitleText.Text = app.DisplayTitle;
        SelectedSourceBadge.Text = app.Source.ToString().ToUpperInvariant();
        SelectedPathText.Text = !string.IsNullOrWhiteSpace(app.ExecutablePath) ? app.ExecutablePath : (app.LaunchUri ?? app.AppUserModelId ?? string.Empty);

        var lastUsed = app.LastLaunchedUtc.HasValue
            ? $"{_runtime.L.T("Home.LastUsed")}: {app.LastLaunchedUtc.Value.ToLocalTime():g}"
            : _runtime.L.T("Home.NeverUsed");
        SelectedLastUsedText.Text = lastUsed;

        bool isRunning = !string.IsNullOrWhiteSpace(app.ExecutablePath) && _runningExePaths.Contains(app.ExecutablePath);
        LaunchBtn.Content = isRunning ? _runtime.L.T("Home.ReturnToApp") : _runtime.L.T("Home.Launch");
        PinBtn.Content = app.IsPinned ? _runtime.L.T("Home.Unpin") : _runtime.L.T("Home.Pin");
        FavoriteBtn.Content = app.IsFavorite ? $"★ {_runtime.L.T("Home.Favorite")}" : _runtime.L.T("Home.Favorite");
        DetailsBtn.Content = _runtime.L.T("Home.Details");
        OpenOtherScreenBtn.Content = _runtime.L.T("Home.OpenOtherScreen");

        SelectedCoverImage.Source = LoadBitmap(app.EffectiveCoverPath);
        SelectedIconImage.Source = LoadBitmap(app.IconCachePath ?? app.EffectiveCoverPath);

        var backdropPath = app.EffectiveBackdropPath ?? _runtime.Profiles.ActiveProfile?.CustomBackgroundPath;
        var bmp = LoadBitmap(backdropPath);
        HeroBackdrop.Source = bmp;
        if (bmp is not null && !(_runtime.Profiles.ActiveProfile?.Ui.ReducedMotion ?? false))
        {
            var anim = new DoubleAnimation(0.08, 0.32, TimeSpan.FromMilliseconds(320));
            HeroBackdrop.BeginAnimation(OpacityProperty, anim);
        }
    }

    private static BitmapImage? LoadBitmap(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(path, UriKind.Absolute);
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed) return typed;
            var nested = FindVisualChild<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private void OnCardFocused(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: HomeCardVm vm })
            SelectFromPointer(vm);
    }

    private void OnCardHovered(object sender, MouseEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: HomeCardVm vm })
            SelectFromPointer(vm);
    }

    private void OnCardClicked(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: HomeCardVm vm })
            LaunchRequested?.Invoke(this, vm.App);
    }

    private void OnLaunchSelected(object sender, RoutedEventArgs e)
    {
        if (_selectedApp is not null) LaunchRequested?.Invoke(this, _selectedApp);
    }

    private void OnLaunchOtherScreen(object sender, RoutedEventArgs e)
    {
        if (_selectedApp is not null) LaunchOtherScreenRequested?.Invoke(this, _selectedApp);
    }

    private void OnPinSelected(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _selectedApp is null) return;
        _runtime.Profiles.TogglePinned(_selectedApp.Id);
        _runtime.Library.ReapplyProfileState();
        Refresh();
    }

    private void OnFavoriteSelected(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _selectedApp is null) return;
        _runtime.Profiles.ToggleFavorite(_selectedApp.Id);
        _runtime.Library.ReapplyProfileState();
        Refresh();
    }

    private void OnDetailsSelected(object sender, RoutedEventArgs e)
    {
        if (_selectedApp is not null) DetailsRequested?.Invoke(this, _selectedApp);
    }

    private void OnRescanClicked(object sender, RoutedEventArgs e)
    {
        if (_runtime is not null)
            _ = _runtime.Library.RefreshLibraryAsync();
    }
}


