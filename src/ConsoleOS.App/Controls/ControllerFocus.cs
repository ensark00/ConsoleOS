using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using Keyboard = System.Windows.Input.Keyboard;
using System.Windows.Media;
using ConsoleOS.Core.Models;
using Control = System.Windows.Controls.Control;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using ToggleButton = System.Windows.Controls.Primitives.ToggleButton;
using TextBox = System.Windows.Controls.TextBox;
using PasswordBox = System.Windows.Controls.PasswordBox;
using ComboBox = System.Windows.Controls.ComboBox;
using Slider = System.Windows.Controls.Slider;
using ListBox = System.Windows.Controls.ListBox;

namespace ConsoleOS.App.Controls;

internal static class ControllerFocus
{
    public static bool Handle(UIElement root, ControllerAction action, Action<string, bool, Action<string>> openKeyboard)
    {
        var current = Keyboard.FocusedElement as UIElement;
        if (current is null || !root.IsAncestorOf(current))
        {
            var first = Descendants(root).OfType<Control>().FirstOrDefault(c => c.IsVisible && c.IsEnabled && c.Focusable && c.IsTabStop);
            return first?.Focus() ?? false;
        }
        if (action == ControllerAction.Confirm)
        {
            switch (current)
            {
                case PasswordBox pin: openKeyboard(pin.Password, true, value => pin.Password = value); return true;
                case TextBox text when !text.IsReadOnly: openKeyboard(text.Text, false, value => text.Text = value); return true;
                case ComboBox combo when combo.Items.Count > 0: combo.SelectedIndex = (combo.SelectedIndex + 1) % combo.Items.Count; return true;
                case ToggleButton toggle:
                    if (UIElementAutomationPeer.CreatePeerForElement(toggle)?.GetPattern(PatternInterface.Toggle) is IToggleProvider t) { t.Toggle(); return true; }
                    if (UIElementAutomationPeer.CreatePeerForElement(toggle)?.GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider select) { select.Select(); return true; }
                    break;
                case ButtonBase button:
                    if (UIElementAutomationPeer.CreatePeerForElement(button)?.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke) { invoke.Invoke(); return true; }
                    break;
            }
        }
        if (action is ControllerAction.Left or ControllerAction.Right)
        {
            int delta = action == ControllerAction.Right ? 1 : -1;
            if (current is Slider slider) { slider.Value = Math.Clamp(slider.Value + delta * Math.Max(slider.SmallChange, .01), slider.Minimum, slider.Maximum); return true; }
            if (current is ComboBox combo && combo.Items.Count > 0) { combo.SelectedIndex = Math.Clamp(combo.SelectedIndex + delta, 0, combo.Items.Count - 1); return true; }
        }
        var direction = action switch
        {
            ControllerAction.Left => FocusNavigationDirection.Left,
            ControllerAction.Right => FocusNavigationDirection.Right,
            ControllerAction.Up => FocusNavigationDirection.Up,
            ControllerAction.Down => FocusNavigationDirection.Down,
            _ => (FocusNavigationDirection?)null
        };
        if (direction is null) return false;
        // Predict first to keep focus within the active overlay/page.
        if (current.PredictFocus(direction.Value) is UIElement target && root.IsAncestorOf(target)) return target.Focus();
        return true;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
}

