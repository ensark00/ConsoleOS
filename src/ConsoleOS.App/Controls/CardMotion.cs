using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Button = System.Windows.Controls.Button;

namespace ConsoleOS.App.Controls;

public class CardSelection : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private bool _selected;
    public bool IsSelected { get => _selected; set { if (_selected == value) return; _selected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected))); } }
    public bool Animate { get; init; } = true;
}

public static class CardMotion
{
    public static readonly DependencyProperty SelectedProperty = DependencyProperty.RegisterAttached("Selected", typeof(bool), typeof(CardMotion), new PropertyMetadata(false, Changed));
    public static void SetSelected(DependencyObject obj, bool value) => obj.SetValue(SelectedProperty, value);
    public static bool GetSelected(DependencyObject obj) => (bool)obj.GetValue(SelectedProperty);
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached("Enabled", typeof(bool), typeof(CardMotion), new PropertyMetadata(true));
    public static void SetEnabled(DependencyObject obj, bool value) => obj.SetValue(EnabledProperty, value);
    public static bool GetEnabled(DependencyObject obj) => (bool)obj.GetValue(EnabledProperty);
    private static void Changed(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Button button) return;
        if (button.RenderTransform is not ScaleTransform scale || scale.IsFrozen) button.RenderTransform = scale = new ScaleTransform(1, 1);
        button.RenderTransformOrigin = new System.Windows.Point(.5, .5);
        bool selected = (bool)e.NewValue;
        System.Windows.Controls.Panel.SetZIndex(button, selected ? 1 : 0);
        double target = selected ? 1.08 : 1.0;
        double x = scale.ScaleX, y = scale.ScaleY;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, null); scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        scale.ScaleX = target; scale.ScaleY = target;
        if (!GetEnabled(button) || !button.IsLoaded) return;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(x, target, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(y, target, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
    }
}
