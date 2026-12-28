using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using ConsoleOS.App.Services;
using ConsoleOS.Core.Models;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ConsoleOS.App.Controls;

public partial class BootOverlayControl : System.Windows.Controls.UserControl
{
    public event EventHandler? BootCompleted;
    private bool _finished;
    private CancellationTokenSource? _cts;

    public BootOverlayControl()
    {
        InitializeComponent();
    }

    public async Task PlayAsync(ConsoleRuntime runtime)
    {
        _finished = false;
        _cts?.Cancel();
        _cts = new CancellationTokenSource();

        StatusText.Text = runtime.L.T("Boot.Initializing");
        SkipHintText.Text = runtime.L.T("Boot.SkipHint");

        var mode = runtime.Settings.BootAnimationMode;
        var previousProfile = runtime.Profiles.ActiveProfile ?? runtime.Profiles.Profiles.OrderByDescending(p => p.LastUsedUtc).FirstOrDefault();
        bool reduced = previousProfile?.Ui.ReducedMotion ?? false;
        if (mode == BootAnimationMode.None)
        {
            CompleteBoot();
            return;
        }

        double totalMs = (mode == BootAnimationMode.Fast || reduced) ? 1100 : 3400;
        if (runtime.Settings.StartupSoundEnabled)
            runtime.Sounds.PlayBootChime();

        if (!reduced)
            SpawnConvergingParticles((int)(totalMs * 0.55));

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var glowFade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(totalMs * 0.45)) { EasingFunction = ease };
        var glowScale = new DoubleAnimation(0.45, 1.08, TimeSpan.FromMilliseconds(totalMs * 0.75)) { EasingFunction = ease };
        AmbientGlow.BeginAnimation(OpacityProperty, glowFade);
        AmbientScale.BeginAnimation(ScaleTransform.ScaleXProperty, glowScale);
        AmbientScale.BeginAnimation(ScaleTransform.ScaleYProperty, glowScale);

        var emblemFade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(totalMs * 0.38))
        {
            BeginTime = TimeSpan.FromMilliseconds(totalMs * 0.24),
            EasingFunction = ease
        };
        var emblemScale = new DoubleAnimation(0.76, 1.0, TimeSpan.FromMilliseconds(totalMs * 0.44))
        {
            BeginTime = TimeSpan.FromMilliseconds(totalMs * 0.24),
            EasingFunction = ease
        };
        EmblemGroup.BeginAnimation(OpacityProperty, emblemFade);
        EmblemScale.BeginAnimation(ScaleTransform.ScaleXProperty, emblemScale);
        EmblemScale.BeginAnimation(ScaleTransform.ScaleYProperty, emblemScale);

        if (!reduced)
        {
            var ringFade = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(totalMs * 0.28) };
            ringFade.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            ringFade.KeyFrames.Add(new EasingDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));
            ringFade.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(totalMs * 0.45))));
            PulseRing.BeginAnimation(OpacityProperty, ringFade);

            var ringScale = new DoubleAnimation(0.4, 2.35, TimeSpan.FromMilliseconds(totalMs * 0.48))
            {
                BeginTime = TimeSpan.FromMilliseconds(totalMs * 0.28),
                EasingFunction = ease
            };
            PulseScale.BeginAnimation(ScaleTransform.ScaleXProperty, ringScale);
            PulseScale.BeginAnimation(ScaleTransform.ScaleYProperty, ringScale);
        }

        try
        {
            await Task.Delay((int)totalMs, _cts.Token);
            CompleteBoot();
        }
        catch (TaskCanceledException) { }
    }

    public void Skip() => CompleteBoot();

    private void CompleteBoot()
    {
        if (_finished) return;
        _finished = true;
        _cts?.Cancel();
        ParticleCanvas.Children.Clear();
        BootCompleted?.Invoke(this, EventArgs.Empty);
    }

    private void SpawnConvergingParticles(int durationMs)
    {
        ParticleCanvas.Children.Clear();
        var rng = new Random(2026);
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseInOut };

        for (int i = 0; i < 20; i++)
        {
            double angle = (Math.PI * 2 * i) / 20.0 + rng.NextDouble() * 0.25;
            double radius = 210 + rng.Next(40, 140);
            double startX = 320 + Math.Cos(angle) * radius;
            double startY = 320 + Math.Sin(angle) * radius;
            double size = rng.Next(4, 9);

            var dot = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = new SolidColorBrush(i % 2 == 0 ? Color.FromRgb(88, 208, 255) : Color.FromRgb(47, 128, 255))
            };
            Canvas.SetLeft(dot, startX);
            Canvas.SetTop(dot, startY);
            ParticleCanvas.Children.Add(dot);

            var dur = TimeSpan.FromMilliseconds(durationMs);
            var ax = new DoubleAnimation(startX, 320 - size / 2, dur) { EasingFunction = ease };
            var ay = new DoubleAnimation(startY, 320 - size / 2, dur) { EasingFunction = ease };
            var op = new DoubleAnimationUsingKeyFrames();
            op.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            op.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs * 0.35))));
            op.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(dur)));

            dot.BeginAnimation(Canvas.LeftProperty, ax);
            dot.BeginAnimation(Canvas.TopProperty, ay);
            dot.BeginAnimation(OpacityProperty, op);
        }
    }

    private void OnSkipClicked(object sender, MouseButtonEventArgs e) => Skip();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Space or Key.Enter or Key.Escape)
            Skip();
    }
}

