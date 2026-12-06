using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SkyBadge.Controls;

/// <summary>
/// 平滑滚动。滚轮只移动目标位置，画面按剩余距离连续跟上，不重开缓动，也不越过终点。
/// </summary>
public sealed class SmoothScrollViewer : ScrollViewer
{
    private bool _running;
    private double _offset;
    private double _target;
    private TimeSpan _lastTime;
    private const double StepPixels = 56;
    private const double FollowRate = 16;

    public SmoothScrollViewer()
    {
        PreviewMouseWheel += OnPreviewWheel;
        Unloaded += (_, _) => Stop(false);
    }

    private void OnPreviewWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || ScrollableHeight <= 0 || e.Delta == 0) return;
        ScrollByWheel(e.Delta);
        e.Handled = true;
    }

    public new void ScrollToTop()
    {
        Stop(false);
        _offset = 0;
        _target = 0;
        ScrollToVerticalOffset(0);
    }

    public void ScrollByWheel(int delta)
    {
        if (delta == 0) return;
        ScrollBySmooth(-delta / 120.0 * StepPixels);
    }

    public void Nudge(double delta)
    {
        if (Math.Abs(delta) < 0.1 || ScrollableHeight <= 0) return;
        if (_running && Math.Abs(_target - _offset) > 28) return;
        ScrollBySmooth(delta);
    }

    public void ScrollBySmooth(double delta)
    {
        var max = Math.Max(0, ScrollableHeight);
        if (max <= 0 || delta == 0) return;

        if (!SystemParameters.ClientAreaAnimation)
        {
            ScrollToVerticalOffset(Math.Clamp(VerticalOffset + delta, 0, max));
            return;
        }

        if (!_running) _offset = VerticalOffset;
        var origin = _running ? _target : _offset;
        _target = Math.Clamp(origin + delta, 0, max);
        Start();
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        if (_running)
        {
            _offset = VerticalOffset;
            _target = _offset;
            Stop(false);
        }

        base.OnPreviewMouseDown(e);
    }

    private void Start()
    {
        if (_running) return;
        _running = true;
        _lastTime = TimeSpan.Zero;
        CompositionTarget.Rendering += OnRendering;
    }

    private void Stop(bool snap)
    {
        if (!_running) return;
        _running = false;
        CompositionTarget.Rendering -= OnRendering;
        _lastTime = TimeSpan.Zero;
        if (snap) ScrollToVerticalOffset(_target);
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (e is not RenderingEventArgs args) return;

        var time = args.RenderingTime;
        var dt = _lastTime == TimeSpan.Zero ? 1.0 / 60 : (time - _lastTime).TotalSeconds;
        _lastTime = time;
        if (dt <= 0) return;
        if (dt > 0.05) dt = 0.05;

        var max = Math.Max(0, ScrollableHeight);
        _target = Math.Clamp(_target, 0, max);
        var remaining = _target - _offset;
        if (Math.Abs(remaining) < 0.2)
        {
            _offset = _target;
            Stop(true);
            return;
        }

        // 每帧只消化剩余距离的一部分，新的滚轮只会把目标挪远，速度不会突然重来。
        _offset += remaining * (1 - Math.Exp(-FollowRate * dt));
        ScrollToVerticalOffset(_offset);
    }
}
