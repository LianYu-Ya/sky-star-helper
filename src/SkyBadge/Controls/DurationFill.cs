using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SkyBadge.Models;

namespace SkyBadge.Controls;

public class DurationFill : Border
{
    public static readonly DependencyProperty FullHeightProperty = DependencyProperty.Register(
        nameof(FullHeight), typeof(double), typeof(DurationFill), new PropertyMetadata(36d));

    public double FullHeight
    {
        get => (double)GetValue(FullHeightProperty);
        set => SetValue(FullHeightProperty, value);
    }

    private readonly DispatcherTimer _clock;
    private BadgeEntry? _entry;

    public DurationFill()
    {
        IsHitTestVisible = false;
        VerticalAlignment = VerticalAlignment.Bottom;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        CornerRadius = new CornerRadius(8);
        Background = new SolidColorBrush(Color.FromArgb(0x66, 0x94, 0xC8, 0xFF));
        Visibility = Visibility.Collapsed;
        _clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(32) };
        _clock.Tick += (_, _) => Pulse();
        DataContextChanged += (_, _) => Hook();
        Loaded += (_, _) =>
        {
            Hook();
            if (!_clock.IsEnabled) _clock.Start();
        };
        Unloaded += (_, _) =>
        {
            _clock.Stop();
            if (_entry is not null) _entry.PropertyChanged -= OnEntry;
        };
    }

    private void Hook()
    {
        if (_entry is not null) _entry.PropertyChanged -= OnEntry;
        _entry = DataContext as BadgeEntry;
        if (_entry is not null) _entry.PropertyChanged += OnEntry;
        Pulse();
    }

    private void OnEntry(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BadgeEntry.DurationRatio) or nameof(BadgeEntry.ShowDurationBar))
            Pulse();
    }

    private void Pulse()
    {
        if (_entry is null || !_entry.ShowDurationBar)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        Visibility = Visibility.Visible;
        Height = Math.Clamp(_entry.DurationRatio, 0, 1) * FullHeight;
        InvalidateVisual();
    }
}
