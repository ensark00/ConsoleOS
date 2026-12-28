using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ConsoleOS.App.Services;
using ConsoleOS.App.Controls;
using ConsoleOS.Core.Models;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ConsoleOS.App.Views;

public partial class FilesView : System.Windows.Controls.UserControl
{
    public sealed class FileItemVm
    {
        public FileItemInfo Info { get; init; } = null!;
        public bool IsSelectedInMulti { get; set; }
        public string DisplayName => IsSelectedInMulti ? $"[✓] {Info.Name}" : Info.Name;
        public string Glyph => Info.IsDirectory ? "📁" : "📄";
        public string? ThumbnailPath => Info.ThumbnailPath;
        public string SizeText => Info.IsDirectory ? "Folder" : FormatBytes(Info.SizeBytes);
        public string ModifiedText => Info.ModifiedUtc.ToLocalTime().ToString("g");
        public Brush RowBackground => IsSelectedInMulti
            ? new SolidColorBrush(Color.FromArgb(90, 47, 128, 255))
            : Brushes.Transparent;

        private static string FormatBytes(long b) => b switch
        {
            < 1024 => $"{b} B",
            < 1024 * 1024 => $"{b / 1024.0:F1} KB",
            < 1024L * 1024 * 1024 => $"{b / (1024.0 * 1024.0):F1} MB",
            _ => $"{b / (1024.0 * 1024.0 * 1024.0):F2} GB"
        };
    }

    private ConsoleRuntime? _runtime;
    private readonly Stack<string> _backStack = new();
    private readonly Stack<string> _forwardStack = new();
    private string _currentPath = string.Empty;
    private List<FileItemVm> _items = new();
    private List<string> _clipboardPaths = new();
    private bool _clipboardIsMove;
    private bool _multiSelectMode;
    private bool _isGridMode;
    private CancellationTokenSource? _searchCts;
    private Action<string>? _promptAction;
    private bool _controlFocus;
    public Action<string, bool, Action<string>>? OpenKeyboard { get; set; }

    public event EventHandler<string>? RequestVirtualKeyboard;

    public FilesView()
    {
        InitializeComponent();
    }

    public void Bind(ConsoleRuntime runtime)
    {
        _runtime = runtime;
        RefreshSidebar();
        if (string.IsNullOrWhiteSpace(_currentPath))
        {
            var initial = runtime.FileManager.GetKnownFolders().FirstOrDefault()?.Path
                          ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            _ = NavigateToAsync(initial, pushHistory: false);
        }
    }

    public void ApplyKeyboardSearch(string text)
    {
        SearchBox.Text = text;
    }

    public bool HandleControllerAction(ControllerAction action)
    {
        if (PromptModal.Visibility == Visibility.Visible)
        {
            if (action == ControllerAction.Back) { OnPromptCancel(this, new RoutedEventArgs()); return true; }
            if (OpenKeyboard is not null) return ControllerFocus.Handle(PromptModal, action, OpenKeyboard);
            return true;
        }

        if (_controlFocus && OpenKeyboard is not null)
        {
            if (action == ControllerAction.Back) { _controlFocus = false; FilesListBox.Focus(); return true; }
            return ControllerFocus.Handle(this, action, OpenKeyboard);
        }
        if (action == ControllerAction.Left || action == ControllerAction.Right)
        {
            _controlFocus = true;
            if (action == ControllerAction.Right) NewFolderBtn.Focus();
            else if (SidebarFolders.ItemContainerGenerator.ContainerFromIndex(0) is ContentPresenter cp && VisualTreeHelper.GetChildrenCount(cp) > 0 && VisualTreeHelper.GetChild(cp, 0) is System.Windows.Controls.Button btn) btn.Focus();
            else NewFolderBtn.Focus();
            return true;
        }

        switch (action)
        {
            case ControllerAction.Up when FilesListBox.Items.Count > 0:
                FilesListBox.SelectedIndex = Math.Max(0, FilesListBox.SelectedIndex - 1);
                FilesListBox.ScrollIntoView(FilesListBox.SelectedItem);
                return true;
            case ControllerAction.Down when FilesListBox.Items.Count > 0:
                FilesListBox.SelectedIndex = Math.Min(FilesListBox.Items.Count - 1, FilesListBox.SelectedIndex + 1);
                FilesListBox.ScrollIntoView(FilesListBox.SelectedItem);
                return true;
            case ControllerAction.Confirm:
                ActivateSelectedItem();
                return true;
            case ControllerAction.Back:
                OnBackClick(this, new RoutedEventArgs());
                return true;
            case ControllerAction.ContextMenu:
                OnToggleMultiSelectClick(this, new RoutedEventArgs());
                return true;
            case ControllerAction.VirtualKeyboard:
                OnKeyboardSearchClick(this, new RoutedEventArgs());
                return true;
        }
        return false;
    }

    private void RefreshSidebar()
    {
        if (_runtime is null) return;
        var list = _runtime.FileManager.GetKnownFolders().ToList();
        var profile = _runtime.Profiles.ActiveProfile;
        if (profile is not null)
        {
            foreach (var p in profile.PinnedFolderPaths.Where(Directory.Exists))
            {
                list.Add(new KnownFolderInfo
                {
                    Key = $"Pin_{p}",
                    DisplayName = $"★ {Path.GetFileName(p)}",
                    Path = p
                });
            }
        }
        SidebarFolders.ItemsSource = list;
    }

    private async Task NavigateToAsync(string path, bool pushHistory = true)
    {
        if (_runtime is null || string.IsNullOrWhiteSpace(path)) return;
        if (pushHistory && !string.IsNullOrWhiteSpace(_currentPath) && !_currentPath.Equals(path, StringComparison.OrdinalIgnoreCase))
        {
            _backStack.Push(_currentPath);
            _forwardStack.Clear();
        }

        _currentPath = path;
        CurrentPathText.Text = path;
        ErrorBanner.Visibility = Visibility.Collapsed;

        var (items, error) = await _runtime.FileManager.ListDirectoryAsync(path);
        if (!string.IsNullOrWhiteSpace(error))
        {
            ErrorBannerText.Text = error;
            ErrorBanner.Visibility = Visibility.Visible;
        }

        _items = items.Select(i => new FileItemVm { Info = i }).ToList();
        FilesListBox.ItemsSource = _items;
        EmptyFolderText.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_items.Count > 0) FilesListBox.SelectedIndex = 0;
    }

    private void ActivateSelectedItem()
    {
        if (FilesListBox.SelectedItem is not FileItemVm vm || _runtime is null) return;
        if (_multiSelectMode)
        {
            vm.IsSelectedInMulti = !vm.IsSelectedInMulti;
            FilesListBox.Items.Refresh();
            return;
        }

        if (vm.Info.IsDirectory)
        {
            _ = NavigateToAsync(vm.Info.FullPath);
        }
        else
        {
            var (ok, err) = _runtime.FileManager.OpenWithDefaultApp(vm.Info.FullPath);
            if (!ok && err is not null) ShowError(err);
        }
    }

    private List<string> GetTargetPaths()
    {
        var multi = _items.Where(i => i.IsSelectedInMulti).Select(i => i.Info.FullPath).ToList();
        if (multi.Count > 0) return multi;
        if (FilesListBox.SelectedItem is FileItemVm vm) return new List<string> { vm.Info.FullPath };
        return new List<string>();
    }

    private void ShowError(string message)
    {
        ErrorBannerText.Text = message;
        ErrorBanner.Visibility = Visibility.Visible;
    }

    private void ShowPrompt(string title, string message, string initialInput, bool showInput, Action<string> onConfirm)
    {
        PromptTitle.Text = title;
        PromptMessage.Text = message;
        PromptInput.Text = initialInput;
        PromptInput.Visibility = showInput ? Visibility.Visible : Visibility.Collapsed;
        _promptAction = onConfirm;
        PromptModal.Visibility = Visibility.Visible;
        if (showInput) { PromptInput.Focus(); PromptInput.SelectAll(); }
    }

    private void OnSidebarFolderClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: string path })
            _ = NavigateToAsync(path);
    }

    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (_backStack.Count == 0) return;
        _forwardStack.Push(_currentPath);
        _ = NavigateToAsync(_backStack.Pop(), pushHistory: false);
    }

    private void OnForwardClick(object sender, RoutedEventArgs e)
    {
        if (_forwardStack.Count == 0) return;
        _backStack.Push(_currentPath);
        _ = NavigateToAsync(_forwardStack.Pop(), pushHistory: false);
    }

    private void OnUpClick(object sender, RoutedEventArgs e)
    {
        var parent = Directory.GetParent(_currentPath.TrimEnd('\\'));
        if (parent is not null)
            _ = NavigateToAsync(parent.FullName);
    }

    private void OnToggleViewClick(object sender, RoutedEventArgs e)
    {
        _isGridMode = !_isGridMode;
        ViewToggleBtn.Content = _isGridMode ? "Liste Görünümü" : "Izgara / Liste";
    }

    private void OnToggleMultiSelectClick(object sender, RoutedEventArgs e)
    {
        _multiSelectMode = !_multiSelectMode;
        if (!_multiSelectMode)
        {
            foreach (var item in _items) item.IsSelectedInMulti = false;
            FilesListBox.Items.Refresh();
        }
        MultiSelectBtn.Content = _multiSelectMode ? "Çoklu Seçim: Açık" : "Çoklu Seçim: Kapalı";
    }

    private void OnNewFolderClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        ShowPrompt("Yeni Klasör", "Oluşturulacak klasör adını girin:", "Yeni Klasör", true, name =>
        {
            var (ok, err) = _runtime.FileManager.CreateDirectory(_currentPath, name);
            if (!ok && err is not null) ShowError(err);
            else _ = NavigateToAsync(_currentPath, pushHistory: false);
        });
    }

    private void OnPinCurrentFolderClick(object sender, RoutedEventArgs e)
    {
        var profile = _runtime?.Profiles.ActiveProfile;
        if (profile is null || string.IsNullOrWhiteSpace(_currentPath)) return;
        if (!profile.PinnedFolderPaths.Contains(_currentPath, StringComparer.OrdinalIgnoreCase))
        {
            profile.PinnedFolderPaths.Add(_currentPath);
            _runtime!.Profiles.UpdateProfile(profile);
            RefreshSidebar();
        }
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        _clipboardPaths = GetTargetPaths();
        _clipboardIsMove = false;
        PasteBtn.Visibility = _clipboardPaths.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnMoveClick(object sender, RoutedEventArgs e)
    {
        _clipboardPaths = GetTargetPaths();
        _clipboardIsMove = true;
        PasteBtn.Visibility = _clipboardPaths.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnPasteClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || _clipboardPaths.Count == 0) return;
        var (ok, err) = _clipboardIsMove
            ? await _runtime.FileManager.MoveItemsAsync(_clipboardPaths, _currentPath)
            : await _runtime.FileManager.CopyItemsAsync(_clipboardPaths, _currentPath);
        if (!ok && err is not null) ShowError(err);
        _clipboardPaths.Clear();
        PasteBtn.Visibility = Visibility.Collapsed;
        await NavigateToAsync(_currentPath, pushHistory: false);
    }

    private void OnRenameClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null || FilesListBox.SelectedItem is not FileItemVm vm) return;
        ShowPrompt("Yeniden Adlandır", "Yeni adı girin:", vm.Info.Name, true, name =>
        {
            var (ok, err) = _runtime.FileManager.RenameItem(vm.Info.FullPath, name);
            if (!ok && err is not null) ShowError(err);
            else _ = NavigateToAsync(_currentPath, pushHistory: false);
        });
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        var targets = GetTargetPaths();
        if (targets.Count == 0) return;
        ShowPrompt("Geri Dönüşüm Kutusuna Taşı",
            $"{targets.Count} öğeyi Geri Dönüşüm Kutusuna taşımak istiyor musunuz?", "", false, confirmInput =>
        {
            var (ok, err) = _runtime.FileManager.DeleteToRecycleBin(targets);
            if (!ok && err is not null) ShowError(err);
            else _ = NavigateToAsync(_currentPath, pushHistory: false);
        });
    }

    private async void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (_runtime is null) return;
        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        var ct = _searchCts.Token;
        var q = SearchBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(q))
        {
            await NavigateToAsync(_currentPath, pushHistory: false);
            return;
        }

        try
        {
            await Task.Delay(220, ct);
            var results = await _runtime.FileManager.SearchDirectoryAsync(_currentPath, q, 180, ct);
            _items = results.Select(i => new FileItemVm { Info = i }).ToList();
            FilesListBox.ItemsSource = _items;
            EmptyFolderText.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (TaskCanceledException) { }
    }

    private void OnKeyboardSearchClick(object sender, RoutedEventArgs e)
        => RequestVirtualKeyboard?.Invoke(this, SearchBox.Text);

    private void OnItemDoubleClick(object sender, MouseButtonEventArgs e) => ActivateSelectedItem();

    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) ActivateSelectedItem();
    }

    private void OnPromptCancel(object sender, RoutedEventArgs e)
    {
        PromptModal.Visibility = Visibility.Collapsed;
        _promptAction = null;
    }

    private void OnPromptConfirm(object sender, RoutedEventArgs e)
    {
        var act = _promptAction;
        var input = PromptInput.Text;
        PromptModal.Visibility = Visibility.Collapsed;
        _promptAction = null;
        act?.Invoke(input);
    }
}

