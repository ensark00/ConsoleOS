using System.Windows;
using System.Windows.Controls;
using ConsoleOS.Core.Models;
using ConsoleOS.Core.Services;
using Button = System.Windows.Controls.Button;

namespace ConsoleOS.App.Controls;

public partial class VirtualKeyboardControl : System.Windows.Controls.UserControl
{
    private const string ShiftKey = "Shift";
    private static readonly string[] KeySet =
    {
        "1","2","3","4","5","6","7","8","9","0","-",
        "q","w","e","r","t","y","u","\u0131","o","p","\u011f",
        "a","s","d","f","g","h","j","k","l","\u015f","i",
        "z","x","c","v","b","n","m","\u00f6","\u00e7","\u00fc",".",
        ShiftKey,"@","_","+","!","?",":","/","(",")","," 
    };

    private readonly List<Button> _keyButtons = new();
    private int _focusedIndex;
    private bool _secret;
    private bool _uppercase;
    private string _secretValue = string.Empty;

    public event EventHandler<string>? Submitted;
    public event EventHandler? Cancelled;

    public VirtualKeyboardControl()
    {
        InitializeComponent();
        BuildKeys();
        RefreshKeyLabels();
    }

    public void Open(string initialText = "", bool secret = false)
    {
        _secret = secret;
        _uppercase = false;
        RefreshKeyLabels();
        _secretValue = secret ? initialText : string.Empty;
        InputPreview.IsReadOnly = secret;
        InputPreview.Text = secret ? new string('●', initialText.Length) : initialText;
        _focusedIndex = 11; // 'Q'
        Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke(() => _keyButtons[_focusedIndex].Focus());
    }

    public bool HandleControllerAction(ControllerAction action)
    {
        if (Visibility != Visibility.Visible) return false;
        switch (action)
        {
            case ControllerAction.Up:
                MoveFocus(GridNavigationHelper.MoveDirection.Up);
                return true;
            case ControllerAction.Down:
                MoveFocus(GridNavigationHelper.MoveDirection.Down);
                return true;
            case ControllerAction.Left:
                MoveFocus(GridNavigationHelper.MoveDirection.Left);
                return true;
            case ControllerAction.Right:
                MoveFocus(GridNavigationHelper.MoveDirection.Right);
                return true;
            case ControllerAction.Confirm:
                ActivateKey(KeySet[_focusedIndex]);
                return true;
            case ControllerAction.TabPrev:
            case ControllerAction.TabNext:
                ToggleShift();
                return true;
            case ControllerAction.ContextMenu:
                OnBackspaceClick(this, new RoutedEventArgs());
                return true;
            case ControllerAction.Search:
                AppendChar(" ");
                return true;
            case ControllerAction.QuickPanel:
                OnDoneClick(this, new RoutedEventArgs());
                return true;
            case ControllerAction.Back:
                OnCancelClick(this, new RoutedEventArgs());
                return true;
        }
        return false;
    }

    private void BuildKeys()
    {
        KeysGrid.Children.Clear();
        _keyButtons.Clear();
        foreach (var k in KeySet)
        {
            var btn = new Button
            {
                Content = k,
                Margin = new Thickness(4),
                Height = 48,
                FontSize = 18,
                Style = (Style)FindResource("ConsolePillButton")
            };
            var captured = k;
            btn.Click += (_, _) => ActivateKey(captured);
            KeysGrid.Children.Add(btn);
            _keyButtons.Add(btn);
        }
    }

    private string DisplayKey(string key) => key == ShiftKey ? (_uppercase ? "SHIFT ON" : "Shift") : (_uppercase ? key.ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) : key);
    private void RefreshKeyLabels()
    {
        for (int i = 0; i < _keyButtons.Count; i++) _keyButtons[i].Content = DisplayKey(KeySet[i]);
        ShiftStatus.Text = _uppercase ? "SHIFT ON | LB/RB : off" : "Shift : LB/RB";
    }
    private void ToggleShift() { _uppercase = !_uppercase; RefreshKeyLabels(); }
    private void ActivateKey(string key) { if (key == ShiftKey) ToggleShift(); else AppendChar(DisplayKey(key)); }

    private void MoveFocus(GridNavigationHelper.MoveDirection dir)
    {
        _focusedIndex = GridNavigationHelper.MoveIndexInGrid(_focusedIndex, _keyButtons.Count, 11, dir);
        _keyButtons[_focusedIndex].Focus();
    }

    private void AppendChar(string ch)
    {
        if (_secret) { _secretValue += ch; InputPreview.Text = new string('●', _secretValue.Length); }
        else InputPreview.Text += ch;
        InputPreview.CaretIndex = InputPreview.Text.Length;
    }

    private void OnSpaceClick(object sender, RoutedEventArgs e) => AppendChar(" ");

    private void OnBackspaceClick(object sender, RoutedEventArgs e)
    {
        if (_secret && _secretValue.Length > 0) _secretValue = _secretValue[..^1];
        if (InputPreview.Text.Length > 0)
            InputPreview.Text = InputPreview.Text[..^1];
    }

    private void OnClearClick(object sender, RoutedEventArgs e) { InputPreview.Text = string.Empty; _secretValue = string.Empty; }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        _secretValue = string.Empty; InputPreview.Text = string.Empty;
        Cancelled?.Invoke(this, EventArgs.Empty);
    }

    private void OnDoneClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        var result = _secret ? _secretValue : InputPreview.Text;
        _secretValue = string.Empty; InputPreview.Text = string.Empty;
        Submitted?.Invoke(this, result);
    }
}



