using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ConsoleOS.App.Services;
using ConsoleOS.Core.Models;
using Button = System.Windows.Controls.Button;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ConsoleOS.App.Controls;

public partial class SearchOverlayControl : System.Windows.Controls.UserControl
{
    private ConsoleRuntime? _runtime;
    private CancellationTokenSource? _cts;

    public event EventHandler<SearchResultItem>? ResultActivated;
    public event EventHandler<string>? RequestVirtualKeyboard;
    public event EventHandler? ClosedRequested;

    public SearchOverlayControl()
    {
        InitializeComponent();
    }

    public void Open(ConsoleRuntime runtime)
    {
        _runtime = runtime;
        QueryBox.Text = string.Empty;
        ResultsList.ItemsSource = null;
        Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke(() => QueryBox.Focus());
    }

    public void ApplyQuery(string text)
    {
        QueryBox.Text = text;
        QueryBox.Focus();
    }

    public bool HandleControllerAction(ControllerAction action)
    {
        if (Visibility != Visibility.Visible) return false;
        switch (action)
        {
            case ControllerAction.Up when ResultsList.Items.Count > 0:
                ResultsList.SelectedIndex = Math.Max(0, ResultsList.SelectedIndex - 1);
                ResultsList.ScrollIntoView(ResultsList.SelectedItem);
                return true;
            case ControllerAction.Down when ResultsList.Items.Count > 0:
                ResultsList.SelectedIndex = Math.Min(ResultsList.Items.Count - 1, ResultsList.SelectedIndex + 1);
                ResultsList.ScrollIntoView(ResultsList.SelectedItem);
                return true;
            case ControllerAction.Confirm when ResultsList.SelectedItem is SearchResultItem item:
                Activate(item);
                return true;
            case ControllerAction.VirtualKeyboard:
                OnKeyboardClick(this, new RoutedEventArgs());
                return true;
            case ControllerAction.Back:
                OnCloseClick(this, new RoutedEventArgs());
                return true;
        }
        return false;
    }

    private async void OnQueryChanged(object sender, TextChangedEventArgs e)
    {
        if (_runtime is null) return;
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var q = QueryBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(q))
        {
            ResultsList.ItemsSource = null;
            return;
        }

        try
        {
            await Task.Delay(140, ct);
            var results = await _runtime.Search.SearchAsync(
                q,
                _runtime.Library.Apps,
                _runtime.Settings.IndexedSearchFolders,
                _runtime.L.CurrentLanguage,
                ct);
            ResultsList.ItemsSource = results;
            if (results.Count > 0) ResultsList.SelectedIndex = 0;
        }
        catch (TaskCanceledException) { }
    }

    private void Activate(SearchResultItem item)
    {
        Visibility = Visibility.Collapsed;
        ResultActivated?.Invoke(this, item);
    }

    private void OnOpenResultButton(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: SearchResultItem item }) Activate(item);
    }

    private void OnResultActivate(object sender, MouseButtonEventArgs e)
    {
        if (ResultsList.SelectedItem is SearchResultItem item) Activate(item);
    }

    private void OnResultsKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ResultsList.SelectedItem is SearchResultItem item) Activate(item);
        else if (e.Key == Key.Escape) OnCloseClick(this, new RoutedEventArgs());
    }

    private void OnKeyboardClick(object sender, RoutedEventArgs e)
        => RequestVirtualKeyboard?.Invoke(this, QueryBox.Text);

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        ClosedRequested?.Invoke(this, EventArgs.Empty);
    }
}
