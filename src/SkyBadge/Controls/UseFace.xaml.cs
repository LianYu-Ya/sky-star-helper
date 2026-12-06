using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using SkyBadge.Models;

namespace SkyBadge.Controls;

public partial class UseFace : UserControl
{
    public static readonly DependencyProperty BlueRatioProperty = DependencyProperty.Register(
        nameof(BlueRatio), typeof(double), typeof(UseFace),
        new PropertyMetadata(0d, (d, _) => ((UseFace)d).ApplyBlue()));

    public double BlueRatio
    {
        get => (double)GetValue(BlueRatioProperty);
        set => SetValue(BlueRatioProperty, value);
    }

    private BadgeEntry? _entry;
    private int _seenPulse;
    private int _playId;
    private bool _playing;
    private bool _followCooldown;
    private bool _holdBlue;
    private bool _barPaint;
    private readonly RectangleGeometry _lightClip = new();

    public UseFace()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        Loaded += (_, _) => Hook();
        Unloaded += (_, _) => StopBarPaint();
        SizeChanged += (_, _) => ApplyBlue();
    }

    private void Hook()
    {
        var next = DataContext as BadgeEntry;
        if (!ReferenceEquals(_entry, next))
        {
            _playId++;
            _playing = false;
            _followCooldown = false;
        }
        if (_entry is not null) _entry.PropertyChanged -= OnEntryChanged;
        _entry = next;
        if (_entry is null) return;
        _entry.PropertyChanged += OnEntryChanged;
        _seenPulse = _entry.UsePulse;
        if (!_playing) ApplyRest();
    }

    private void OnEntryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_entry is null) return;
        if (e.PropertyName == nameof(BadgeEntry.UsePulse) && _entry.UsePulse != _seenPulse)
        {
            _seenPulse = _entry.UsePulse;
            Play();
            return;
        }

        if (_playing) return;
        if (e.PropertyName is nameof(BadgeEntry.IsCooling) or nameof(BadgeEntry.ShowCoolingChrome) or nameof(BadgeEntry.Celebrating))
            ApplyRest();
    }

    private async void Play()
    {
        if (_entry is null) return;
        var playId = ++_playId;
        _playing = true;
        _followCooldown = false;
        var entry = _entry;
        entry.SetPaintSecondary(false);
        var willCool = entry.CooldownSeconds is int seconds && seconds > 0;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        ReleaseFace();
        ShowLightOnly();
        SetIcons(check: true, clock: false);
        Check.StrokeDashOffset = 24;
        CheckLight.StrokeDashOffset = 24;
        HandRotate.Angle = 0;
        HandRotateLight.Angle = 0;
        SetBlue(0);
        WhitePlate.Opacity = 0;

        const int successMs = 420;
        await Task.WhenAll(
            Run(Check, Shape.StrokeDashOffsetProperty, 24, 0, successMs, ease),
            Run(CheckLight, Shape.StrokeDashOffsetProperty, 24, 0, successMs, ease),
            CrossfadeText(entry, playId, "成功", successMs));
        if (!Still(entry, playId))
        {
            Bail(playId);
            return;
        }

        if (!willCool)
        {
            await EaseBackToUse(entry, playId, fadeCheck: true);
            if (!Still(entry, playId))
            {
                Bail(playId);
                return;
            }
            entry.EndCelebrate();
            _playing = false;
            return;
        }

        entry.SetPaintSecondary(true);
        SetIcons(check: false, clock: true);
        ShowSplit();
        WhitePlate.Opacity = 0;
        SetBlue(0);
        _holdBlue = true;
        await Task.WhenAll(
            Run(HandRotate, RotateTransform.AngleProperty, 0, 360, 560, ease),
            Run(HandRotateLight, RotateTransform.AngleProperty, 0, 360, 560, ease),
            Run(this, BlueRatioProperty, 1, 0, 560, ease, FillBehavior.Stop),
            CrossfadeText(entry, playId, "冷却中", 560));
        _holdBlue = false;
        if (!Still(entry, playId))
        {
            Bail(playId);
            return;
        }

        Clear(HandRotate, RotateTransform.AngleProperty);
        Clear(HandRotateLight, RotateTransform.AngleProperty);
        HandRotate.Angle = 0;
        HandRotateLight.Angle = 0;
        entry.EndCelebrate();
        ShowSplit();
        SetIcons(check: false, clock: true);
        Label.Text = "冷却中";
        LabelLight.Text = "冷却中";
        _followCooldown = true;
        _playing = false;
        WatchBar();
    }

    private async Task CrossfadeText(BadgeEntry entry, int playId, string text, int ms = 280)
    {
        if (!Still(entry, playId)) return;
        if (Label.Text == text && LabelLight.Text == text && Label.Opacity > 0.9) return;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var before = TextLeft();
        LabelOut.Visibility = Visibility.Visible;
        LabelLightOut.Visibility = Visibility.Visible;
        LabelOut.Text = Label.Text;
        LabelLightOut.Text = LabelLight.Text;
        Label.Text = text;
        LabelLight.Text = text;
        Clear(Label, UIElement.OpacityProperty);
        Clear(LabelLight, UIElement.OpacityProperty);
        Clear(LabelOut, UIElement.OpacityProperty);
        Clear(LabelLightOut, UIElement.OpacityProperty);
        Label.Opacity = 0;
        LabelLight.Opacity = 0;
        LabelOut.Opacity = 1;
        LabelLightOut.Opacity = 1;
        Label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = Label.DesiredSize.Width;
        TextSlot.Width = width;
        TextSlotLight.Width = width;
        UpdateLayout();
        await Task.WhenAll(
            Run(LabelOut, UIElement.OpacityProperty, 1, 0, ms, ease),
            Run(LabelLightOut, UIElement.OpacityProperty, 1, 0, ms, ease),
            Run(Label, UIElement.OpacityProperty, 0, 1, ms, ease),
            Run(LabelLight, UIElement.OpacityProperty, 0, 1, ms, ease),
            Slide(before - TextLeft(), ms));
        if (!Still(entry, playId)) return;
        Clear(Label, UIElement.OpacityProperty);
        Clear(LabelLight, UIElement.OpacityProperty);
        Clear(LabelOut, UIElement.OpacityProperty);
        Clear(LabelLightOut, UIElement.OpacityProperty);
        Label.Opacity = 1;
        LabelLight.Opacity = 1;
        LabelOut.Text = "";
        LabelLightOut.Text = "";
        LabelOut.Visibility = Visibility.Collapsed;
        LabelLightOut.Visibility = Visibility.Collapsed;
        LabelOut.Opacity = 0;
        LabelLightOut.Opacity = 0;
        TextSlot.ClearValue(FrameworkElement.WidthProperty);
        TextSlotLight.ClearValue(FrameworkElement.WidthProperty);
    }

    private double TextLeft()
    {
        var text = DarkRow.Visibility == Visibility.Visible ? (FrameworkElement)Label : LabelLight;
        return text.TranslatePoint(new Point(0, 0), this).X;
    }

    private Task Slide(double fromX, int ms)
    {
        if (Math.Abs(fromX) < 0.5) return Task.CompletedTask;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        return Task.WhenAll(
            Run(DarkShift, TranslateTransform.XProperty, fromX, 0, ms, ease),
            Run(LightShift, TranslateTransform.XProperty, fromX, 0, ms, ease));
    }

    private void ShowLightOnly()
    {
        DarkRow.Visibility = Visibility.Collapsed;
        LightClip.Visibility = Visibility.Visible;
        IconHostLight.Visibility = Visibility.Visible;
        LightClip.Clip = null;
        SetBlue(0);
    }

    private void ShowSplit()
    {
        DarkRow.Visibility = Visibility.Visible;
        LightClip.Visibility = Visibility.Visible;
        IconHost.Visibility = Visibility.Visible;
        IconHostLight.Visibility = Visibility.Visible;
    }

    private async void FadeBackToReady()
    {
        if (_entry is null || _playing) return;
        var entry = _entry;
        var playId = ++_playId;
        _playing = true;
        _followCooldown = false;
        await EaseBackToUse(entry, playId, fadeCheck: false);
        if (!Still(entry, playId))
        {
            Bail(playId);
            return;
        }
        _playing = false;
    }

    private async Task EaseBackToUse(BadgeEntry entry, int playId, bool fadeCheck)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        const int ms = 280;
        var darkIcon = IconHost.Visibility;
        var lightIcon = IconHostLight.Visibility;
        LabelOut.Visibility = Visibility.Visible;
        LabelLightOut.Visibility = Visibility.Visible;
        LabelOut.Text = Label.Text;
        LabelLightOut.Text = LabelLight.Text;
        Label.Text = "使用";
        LabelLight.Text = "使用";
        Clear(Label, UIElement.OpacityProperty);
        Clear(LabelLight, UIElement.OpacityProperty);
        Clear(LabelOut, UIElement.OpacityProperty);
        Clear(LabelLightOut, UIElement.OpacityProperty);
        Label.Opacity = 0;
        LabelLight.Opacity = 0;
        LabelOut.Opacity = 1;
        LabelLightOut.Opacity = 1;
        Label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var textWidth = Label.DesiredSize.Width;
        TextSlot.Width = textWidth;
        TextSlotLight.Width = textWidth;
        IconHost.Visibility = Visibility.Collapsed;
        IconHostLight.Visibility = Visibility.Collapsed;
        UpdateLayout();
        var landed = TextLeft();
        IconHost.Visibility = darkIcon;
        IconHostLight.Visibility = lightIcon;
        UpdateLayout();
        var delta = landed - TextLeft();
        var iconOut = fadeCheck
            ? new[]
            {
                Run(Check, UIElement.OpacityProperty, 1, 0, ms, ease),
                Run(CheckLight, UIElement.OpacityProperty, 1, 0, ms, ease),
            }
            : new[]
            {
                Run(Clock, UIElement.OpacityProperty, 1, 0, ms, ease),
                Run(ClockLight, UIElement.OpacityProperty, 1, 0, ms, ease),
            };
        await Task.WhenAll(
            Run(LabelOut, UIElement.OpacityProperty, 1, 0, ms, ease),
            Run(LabelLightOut, UIElement.OpacityProperty, 1, 0, ms, ease),
            Run(Label, UIElement.OpacityProperty, 0, 1, ms, ease),
            Run(LabelLight, UIElement.OpacityProperty, 0, 1, ms, ease),
            Run(DarkShift, TranslateTransform.XProperty, 0, delta, ms, ease),
            Run(LightShift, TranslateTransform.XProperty, 0, delta, ms, ease),
            iconOut[0],
            iconOut[1]);
        if (!Still(entry, playId)) return;
        IconHost.Visibility = Visibility.Collapsed;
        IconHostLight.Visibility = Visibility.Collapsed;
        Clear(DarkShift, TranslateTransform.XProperty);
        Clear(LightShift, TranslateTransform.XProperty);
        DarkShift.X = 0;
        LightShift.X = 0;
        LabelOut.Text = "";
        LabelLightOut.Text = "";
        LabelOut.Visibility = Visibility.Collapsed;
        LabelLightOut.Visibility = Visibility.Collapsed;
        TextSlot.ClearValue(FrameworkElement.WidthProperty);
        TextSlotLight.ClearValue(FrameworkElement.WidthProperty);
        ShowReady();
    }

    private void SetBlue(double ratio)
    {
        ratio = Math.Clamp(ratio, 0, 1);
        Clear(this, BlueRatioProperty);
        if (Math.Abs(BlueRatio - ratio) > 0.0001)
            BlueRatio = ratio;
        ApplyBlue();
    }

    private void WatchBar()
    {
        if (_barPaint) return;
        CompositionTarget.Rendering += OnCooldownPaint;
        _barPaint = true;
    }

    private void StopBarPaint()
    {
        if (!_barPaint) return;
        CompositionTarget.Rendering -= OnCooldownPaint;
        _barPaint = false;
    }

    private void OnCooldownPaint(object? sender, EventArgs e)
    {
        if (_entry is null || _holdBlue) return;
        if (_entry.ShowCoolingChrome)
        {
            _followCooldown = true;
            WhitePlate.Opacity = 0;
            PaintFollow(_entry.CooldownRatio);
            return;
        }

        if (_playing) return;
        StopBarPaint();
        if (Label.Text == "冷却中" || LabelLight.Text == "冷却中")
            ApplyRest();
    }

    private void PaintFollow(double ratio)
    {
        ratio = Math.Clamp(ratio, 0, 1);
        var width = Math.Max(0, ActualWidth) * ratio;
        if (double.IsNaN(width)) width = 0;
        if (Math.Abs(BlueBar.Width - width) >= 0.25)
            BlueBar.Width = width;
        if (DarkRow.Visibility != Visibility.Visible) return;
        _lightClip.Rect = new Rect(0, 0, width, Math.Max(0, ActualHeight));
        if (!ReferenceEquals(LightClip.Clip, _lightClip))
            LightClip.Clip = _lightClip;
    }

    private void Bail(int playId)
    {
        if (playId != _playId) return;
        _playing = false;
        _holdBlue = false;
        _followCooldown = false;
        ApplyRest();
    }

    private void ShowReady()
    {
        ReleaseFace();
        DarkRow.Visibility = Visibility.Collapsed;
        LightClip.Visibility = Visibility.Visible;
        _entry?.SetPaintSecondary(false);
        IconHost.Visibility = Visibility.Collapsed;
        IconHostLight.Visibility = Visibility.Collapsed;
        Label.Text = "使用";
        LabelLight.Text = "使用";
        LightClip.Clip = null;
        WhitePlate.Opacity = 0;
        SetBlue(0);
        SetIcons(false, false);
    }

    private void SetIcons(bool check, bool clock)
    {
        Clear(Check, UIElement.OpacityProperty);
        Clear(CheckLight, UIElement.OpacityProperty);
        Clear(Clock, UIElement.OpacityProperty);
        Clear(ClockLight, UIElement.OpacityProperty);
        Check.Opacity = check ? 1 : 0;
        CheckLight.Opacity = check ? 1 : 0;
        Clock.Opacity = clock ? 1 : 0;
        ClockLight.Opacity = clock ? 1 : 0;
    }

    private void ApplyRest()
    {
        if (_playing) return;
        ReleaseFace();
        var cooling = _entry?.ShowCoolingChrome == true;
        if (!cooling)
        {
            if (Label.Text == "冷却中" || LabelLight.Text == "冷却中")
            {
                FadeBackToReady();
                return;
            }
            ShowReady();
            return;
        }

        ShowSplit();
        SetIcons(false, true);
        Label.Text = "冷却中";
        LabelLight.Text = "冷却中";
        WhitePlate.Opacity = 0;
        _followCooldown = true;
        SetBlue(_entry?.CooldownRatio ?? 0);
        WatchBar();
    }

    private void ApplyBlue()
    {
        var ratio = Math.Clamp(BlueRatio, 0, 1);
        var width = ActualWidth * ratio;
        if (double.IsNaN(width) || width < 0) width = 0;
        BlueBar.Width = width;
        if (DarkRow.Visibility == Visibility.Visible)
        {
            _lightClip.Rect = new Rect(0, 0, width, Math.Max(0, ActualHeight));
            if (!ReferenceEquals(LightClip.Clip, _lightClip))
                LightClip.Clip = _lightClip;
        }
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        var radius = 4d;
        Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), radius, radius);
        ApplyBlue();
    }

    private void ReleaseFace()
    {
        Clear(Check, Shape.StrokeDashOffsetProperty);
        Clear(CheckLight, Shape.StrokeDashOffsetProperty);
        Clear(HandRotate, RotateTransform.AngleProperty);
        Clear(HandRotateLight, RotateTransform.AngleProperty);
        Clear(this, BlueRatioProperty);
        Clear(DarkShift, TranslateTransform.XProperty);
        Clear(LightShift, TranslateTransform.XProperty);
        TextSlot.ClearValue(FrameworkElement.WidthProperty);
        TextSlotLight.ClearValue(FrameworkElement.WidthProperty);
    }

    private bool Still(BadgeEntry entry, int playId) =>
        _playing && playId == _playId && ReferenceEquals(_entry, entry);

    private static void Clear(IAnimatable target, DependencyProperty property) =>
        target.BeginAnimation(property, null);

    private static Task Run(IAnimatable target, DependencyProperty property, double from, double to, int ms, IEasingFunction ease, FillBehavior fill = FillBehavior.HoldEnd)
    {
        var done = new TaskCompletionSource();
        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = ease,
            FillBehavior = fill,
        };
        animation.Completed += (_, _) => done.TrySetResult();
        target.BeginAnimation(property, animation);
        return done.Task;
    }
}
