using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SkyBadge.Models;
using SkyBadge.ViewModels;
using Wpf.Ui.Controls;

namespace SkyBadge.Controls;

public partial class AutoUseBox : UserControl
{
    private BadgeEntry? _entry;
    private bool _sync;
    private bool _painting;
    private readonly RectangleGeometry _inkClip = new();

    public AutoUseBox()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        Loaded += (_, _) =>
        {
            BadgePageViewModel.Shared.PropertyChanged -= OnShared;
            BadgePageViewModel.Shared.PropertyChanged += OnShared;
            Hook();
            LightClip.Clip = _inkClip;
        };
        SizeChanged += (_, _) =>
        {
            Clip = new RectangleGeometry(new Rect(0, 0, Math.Max(0, ActualWidth), Math.Max(0, ActualHeight)), 4, 4);
            ApplySweep();
        };
        Unloaded += (_, _) =>
        {
            if (_entry is not null) _entry.PropertyChanged -= OnEntry;
            BadgePageViewModel.Shared.PropertyChanged -= OnShared;
            StopPaint();
        };
    }

    private void Hook()
    {
        if (_entry is not null) _entry.PropertyChanged -= OnEntry;
        _entry = DataContext as BadgeEntry;
        if (_entry is not null) _entry.PropertyChanged += OnEntry;
        Pull();
    }

    private void OnShared(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BadgePageViewModel.CanUseBadges) or nameof(BadgePageViewModel.ModuleReady) or "")
            Pull();
    }

    private void OnEntry(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BadgeEntry.AutoRatio) or nameof(BadgeEntry.AutoRunning)
            or nameof(BadgeEntry.AutoMode) or nameof(BadgeEntry.AutoEverySeconds))
            Pull();
    }

    private void Pull()
    {
        if (_entry is null) return;
        _sync = true;
        if (Mode.SelectedIndex != _entry.AutoMode)
            Mode.SelectedIndex = _entry.AutoMode;
        var custom = _entry.AutoMode == 1;
        Clock.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        Marks.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        MarksLight.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        Caption.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
        CaptionLight.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
        if (!Minutes.IsKeyboardFocused)
            Minutes.Text = (_entry.AutoEverySeconds / 60).ToString();
        if (!Seconds.IsKeyboardFocused)
            Seconds.Text = (_entry.AutoEverySeconds % 60).ToString();
        _sync = false;

        ApplySweep();
        SyncPaint();
        Icon.Symbol = _entry.AutoRunning ? SymbolRegular.Pause24 : SymbolRegular.Play24;
        Icon.Foreground = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1B));
        var canUse = BadgePageViewModel.Shared.ModuleReady;
        Toggle.IsEnabled = canUse;
        RunHost.Opacity = canUse ? 1 : 0.45;
        Toggle.ToolTip = !canUse
            ? "请先注入模块"
            : _entry.AutoRunning
                ? "暂停"
                : _entry.CanAuto(out var reason) ? "开始" : reason;
    }

    private void OnMode(object sender, SelectionChangedEventArgs e)
    {
        if (_sync || _entry is null || Mode.SelectedIndex < 0) return;
        _entry.AutoMode = Mode.SelectedIndex;
    }

    private void OnToggle(object sender, RoutedEventArgs e)
    {
        if (_entry is null) return;
        if (!BadgePageViewModel.Shared.ModuleReady)
        {
            Pull();
            return;
        }
        if (!_entry.AutoRunning && !_entry.CanAuto(out _))
        {
            Pull();
            return;
        }
        CommitClock();
        _entry.ToggleAuto();
        BadgePageViewModel.Shared.WakeClock();
        Pull();
    }

    private void OnClock(object sender, RoutedEventArgs e) => CommitClock();

    private void OnClockKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) CommitClock();
    }

    private void CommitClock()
    {
        if (_entry is null) return;
        var minutes = int.TryParse(Minutes.Text.Trim(), out var m) ? m : _entry.AutoEverySeconds / 60;
        var seconds = int.TryParse(Seconds.Text.Trim(), out var s) ? s : _entry.AutoEverySeconds % 60;
        if (minutes < 0) minutes = 0;
        if (seconds < 0) seconds = 0;
        if (seconds > 59) seconds = 59;
        var total = minutes * 60 + seconds;
        if (total < 1) total = 1;
        _entry.AutoEverySeconds = total;
        if (!Minutes.IsKeyboardFocused)
            Minutes.Text = (total / 60).ToString();
        if (!Seconds.IsKeyboardFocused)
            Seconds.Text = (total % 60).ToString();
    }

    private void SyncPaint()
    {
        var run = _entry?.AutoRunning == true;
        if (run == _painting) return;
        if (run) CompositionTarget.Rendering += OnPaint;
        else StopPaint();
        _painting = run;
    }

    private void StopPaint()
    {
        if (!_painting) return;
        CompositionTarget.Rendering -= OnPaint;
        _painting = false;
    }

    private void OnPaint(object? sender, EventArgs e) => ApplySweep();

    private void ApplySweep()
    {
        var ratio = _entry?.SampleAutoRatio(DateTime.Now) ?? 0;
        var width = Math.Max(0, ActualWidth) * ratio;
        if (Math.Abs(Sweep.Width - width) > 0.2) Sweep.Width = width;
        _inkClip.Rect = new Rect(0, 0, width, Math.Max(0, ActualHeight));
    }
}
