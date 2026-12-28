using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ConsoleOS.App.Services;
using ConsoleOS.App.Controls;
using ConsoleOS.Core.Models;
using ConsoleOS.Core.Services;
using Button = System.Windows.Controls.Button;

namespace ConsoleOS.App.Views;

public partial class LibraryGridView : System.Windows.Controls.UserControl
{
    public sealed class LibraryCardVm : CardSelection
    {
        public AppEntry App { get; init; } = null!;
        public string Title => App.DisplayTitle;
        public string SourceText => App.Source.ToString();
        public string? Cover => App.CustomCoverPath ?? (App.CoverCachePath?.EndsWith("_cover.png", StringComparison.OrdinalIgnoreCase) == true ? App.IconCachePath : App.EffectiveCoverPath);
        public double Width { get; init; }
        public double Height { get; init; }
    }

    private ConsoleRuntime? _runtime;
    private AppCategory? _categoryFilter;
    private AppSource? _sourceFilter;
    private List<LibraryCardVm> _cards = new();
    private int _focusedIndex;

    public event EventHandler<AppEntry>? LaunchRequested;
    public event EventHandler<AppEntry>? DetailsRequested;

    public LibraryGridView()
    {
        InitializeComponent();
    }

    public void Bind(ConsoleRuntime runtime, AppCategory? categoryFilter)
    {
        _runtime = runtime;
        _categoryFilter = categoryFilter;
        _sourceFilter = null;
        HeaderTitle.Text = categoryFilter == AppCategory.Game
            ? runtime.L.T("Nav.Games")
            : runtime.L.T("Nav.Apps");
        RescanBtn.Content = runtime.L.T("Common.Rescan");
        BuildFilters();
        Refresh();
    }

    public void Refresh()
    {
        if (_runtime is null) return;
        var query = _runtime.Library.Apps.Where(a => !a.IsHidden);
        if (_categoryFilter == AppCategory.Game)
            query = query.Where(a => a.Category == AppCategory.Game);
        else if (_categoryFilter == AppCategory.Application)
            query = query.Where(a => a.Category != AppCategory.Game);

        if (_sourceFilter.HasValue)
            query = query.Where(a => a.Source == _sourceFilter.Value);

        var (cw, ch) = (_runtime.Profiles.ActiveProfile?.Ui.CardSize ?? CardSizeMode.Standard) switch
        {
            CardSizeMode.Compact => (164.0, 214.0),
            CardSizeMode.Large => (228.0, 298.0),
            _ => (192.0, 250.0)
        };

        _cards = query.Select(a => new LibraryCardVm { App = a, Width = cw, Height = ch, Animate = !(_runtime.Profiles.ActiveProfile?.Ui.ReducedMotion ?? false) }).ToList();
        GridItems.ItemsSource = _cards;
        CountText.Text = $"{_cards.Count}";
        SetSelected(Math.Clamp(_focusedIndex, 0, Math.Max(0, _cards.Count - 1)));
    }

    public bool HandleControllerAction(ControllerAction action)
    {
        if (_cards.Count == 0) return false;
        int cols = Math.Max(1, (int)(GridItems.ActualWidth / (_cards[0].Width + 30)));
        switch (action)
        {
            case ControllerAction.Left:
            case ControllerAction.Right:
            case ControllerAction.Up:
            case ControllerAction.Down:
                var dir = action switch
                {
                    ControllerAction.Left => GridNavigationHelper.MoveDirection.Left,
                    ControllerAction.Right => GridNavigationHelper.MoveDirection.Right,
                    ControllerAction.Up => GridNavigationHelper.MoveDirection.Up,
                    _ => GridNavigationHelper.MoveDirection.Down
                };
                SetSelected(GridNavigationHelper.MoveIndexInGrid(_focusedIndex, _cards.Count, cols, dir));
                FocusCard(_focusedIndex);
                return true;
            case ControllerAction.Confirm:
                LaunchRequested?.Invoke(this, _cards[_focusedIndex].App);
                return true;
            case ControllerAction.ContextMenu:
                DetailsRequested?.Invoke(this, _cards[_focusedIndex].App);
                return true;
        }
        return false;
    }

    private void SetSelected(int index)
    {
        _focusedIndex = index;
        for (int i = 0; i < _cards.Count; i++) _cards[i].IsSelected = i == index;
    }

    private void OnCardFocused(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: LibraryCardVm vm } && _cards.IndexOf(vm) is int i && i >= 0) SetSelected(i);
    }
    private void OnCardHovered(object sender, System.Windows.Input.MouseEventArgs e) => OnCardFocused(sender, e);

    private void FocusCard(int idx)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (GridItems.ItemContainerGenerator.ContainerFromIndex(idx) is ContentPresenter cp &&
                System.Windows.Media.VisualTreeHelper.GetChildrenCount(cp) > 0 &&
                System.Windows.Media.VisualTreeHelper.GetChild(cp, 0) is Button btn)
            {
                btn.Focus();
                btn.BringIntoView();
            }
        });
    }

    private void BuildFilters()
    {
        FilterPanel.Children.Clear();
        AddFilterButton("All", null);
        foreach (var src in Enum.GetValues<AppSource>())
            AddFilterButton(src.ToString(), src);
    }

    private void AddFilterButton(string label, AppSource? source)
    {
        var btn = new Button
        {
            Content = label,
            Margin = new Thickness(0, 0, 8, 0),
            Padding = new Thickness(14, 7, 14, 7),
            Style = (Style)FindResource(source == _sourceFilter ? "AccentPillButton" : "ConsolePillButton")
        };
        btn.Click += (_, _) =>
        {
            _sourceFilter = source;
            BuildFilters();
            Refresh();
        };
        FilterPanel.Children.Add(btn);
    }

    private void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: LibraryCardVm vm })
            LaunchRequested?.Invoke(this, vm.App);
    }

    private void OnItemRightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is Button { Tag: LibraryCardVm vm })
            DetailsRequested?.Invoke(this, vm.App);
    }

    private void OnAddExeClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Executables (*.exe)|*.exe",
            Title = "Add Application (.exe)"
        };
        if (dlg.ShowDialog() == true && !_runtime.Settings.ManualExePaths.Contains(dlg.FileName, StringComparer.OrdinalIgnoreCase))
        {
            _runtime.Settings.ManualExePaths.Add(dlg.FileName);
            _runtime.SaveSettings();
            _ = _runtime.Library.RefreshLibraryAsync();
        }
    }

    private void OnAddFolderClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        using var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
            !_runtime.Settings.CustomScanFolders.Contains(dlg.SelectedPath, StringComparer.OrdinalIgnoreCase))
        {
            _runtime.Settings.CustomScanFolders.Add(dlg.SelectedPath);
            _runtime.SaveSettings();
            _runtime.Library.StartWatchers();
            _ = _runtime.Library.RefreshLibraryAsync();
        }
    }

    private void OnRescanClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is not null)
            _ = _runtime.Library.RefreshLibraryAsync();
    }
}

