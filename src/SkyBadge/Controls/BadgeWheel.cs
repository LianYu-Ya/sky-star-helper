using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SkyBadge.Models;
using SkyBadge.Services;
using SkyBadge.ViewModels;
using Wpf.Ui.Controls;
using Image = System.Windows.Controls.Image;
using TextBlock = System.Windows.Controls.TextBlock;

namespace SkyBadge.Controls;

public class BadgeWheel : Canvas
{
    public static readonly DependencyProperty LiveProperty = DependencyProperty.Register(
        nameof(Live), typeof(bool), typeof(BadgeWheel),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, OnLiveChanged));

    public bool Live
    {
        get => (bool)GetValue(LiveProperty);
        set => SetValue(LiveProperty, value);
    }

    public event EventHandler? CenterClicked;
    public event EventHandler<string>? SlotUsed;

    private readonly Border[] _icons = new Border[WheelStore.MaxSlots];
    private readonly Image[] _images = new Image[WheelStore.MaxSlots];
    private readonly SymbolIcon[] _stars = new SymbolIcon[WheelStore.MaxSlots];
    private readonly TextBlock[] _names = new TextBlock[WheelStore.MaxSlots];
    private readonly BadgeEntry?[] _bound = new BadgeEntry?[WheelStore.MaxSlots];
    private readonly TextBlock _center;

    public BadgeWheel()
    {
        Width = 460;
        Height = 460;
        Background = Brushes.Transparent;
        AllowDrop = true;
        for (var i = 0; i < WheelStore.MaxSlots; i++)
            Children.Add(BuildSlot(i));
        _center = new TextBlock
        {
            Width = 116,
            FontFamily = new FontFamily("Microsoft YaHei UI"),
            FontSize = 13,
            TextAlignment = TextAlignment.Center,
            Foreground = Brushes.Black,
            IsHitTestVisible = false,
        };
        Children.Add(_center);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private static void OnLiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((BadgeWheel)d).RefreshCenter();

    private UIElement BuildSlot(int index)
    {
        var image = new Image { Margin = new Thickness(4), Stretch = Stretch.Uniform };
        var star = new SymbolIcon
        {
            Symbol = SymbolRegular.Star24,
            FontSize = 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        star.SetResourceReference(Control.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
        var plate = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF3, 0xF3)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new Grid { Children = { star, image } },
        };
        var name = new TextBlock
        {
            Width = 64,
            Margin = new Thickness(0, 2, 0, 0),
            FontFamily = new FontFamily("Microsoft YaHei UI"),
            FontSize = 11,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = Brushes.Black,
        };
        var panel = new StackPanel
        {
            Width = 72,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children = { plate, name },
        };
        _images[index] = image;
        _stars[index] = star;
        _icons[index] = plate;
        _names[index] = name;
        return panel;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        WheelStore.Changed += OnWheelChanged;
        BadgePageViewModel.Shared.PropertyChanged += OnModelChanged;
        BadgePageViewModel.Shared.Items.CollectionChanged += OnItemsChanged;
        CompositionTarget.Rendering += OnFrame;
        RefreshSlots();
        RefreshCenter();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        WheelStore.Changed -= OnWheelChanged;
        BadgePageViewModel.Shared.PropertyChanged -= OnModelChanged;
        BadgePageViewModel.Shared.Items.CollectionChanged -= OnItemsChanged;
        CompositionTarget.Rendering -= OnFrame;
        for (var i = 0; i < _bound.Length; i++)
            Unhook(i);
    }

    private int _paintedCount = -1;
    private string _paintedSlots = string.Empty;

    private void OnWheelChanged() => Dispatcher.Invoke(ApplyStore);

    private void ApplyStore()
    {
        var slots = string.Join('\u001f', WheelStore.SlotIds);
        if (_paintedCount != WheelStore.SlotCount || _paintedSlots != slots)
        {
            _paintedCount = WheelStore.SlotCount;
            _paintedSlots = slots;
            RefreshSlots();
            return;
        }

        InvalidateVisual();
        InvalidateArrange();
    }

    private void OnItemsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        => Dispatcher.Invoke(RefreshSlots);

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BadgePageViewModel.CanUseBadges) or nameof(BadgePageViewModel.StatusReady) or "")
            Dispatcher.Invoke(RefreshCenter);
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        if (!IsVisible) return;
        for (var i = 0; i < WheelStore.SlotCount; i++)
        {
            if (Find(WheelStore.SlotIds[i])?.IsCooling == true)
            {
                InvalidateVisual();
                return;
            }
        }
    }

    private void RefreshSlots()
    {
        var wide = WheelStore.SlotCount <= 8;
        for (var i = 0; i < WheelStore.MaxSlots; i++)
        {
            var panel = (StackPanel)Children[i];
            panel.Width = wide ? 72 : 48;
            _names[i].Width = wide ? 64 : 44;
            if (i >= WheelStore.SlotCount)
            {
                Unhook(i);
                panel.Visibility = Visibility.Collapsed;
                continue;
            }

            panel.Visibility = Visibility.Visible;
            Unhook(i);
            var entry = Find(WheelStore.SlotIds[i]);
            _bound[i] = entry;
            if (entry is not null) entry.PropertyChanged += OnEntryChanged;
            PaintSlot(i, entry);
        }

        InvalidateVisual();
        InvalidateArrange();
    }

    private void OnEntryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(BadgeEntry.Name) or nameof(BadgeEntry.Icon) or nameof(BadgeEntry.HasIcon)
            or nameof(BadgeEntry.IsCooling) or nameof(BadgeEntry.CooldownRatio) or ""))
            return;
        Dispatcher.Invoke(() =>
        {
            for (var i = 0; i < _bound.Length; i++)
            {
                if (!ReferenceEquals(_bound[i], sender)) continue;
                PaintSlot(i, _bound[i]);
                InvalidateVisual();
            }
        });
    }

    private void PaintSlot(int index, BadgeEntry? entry)
    {
        if (entry is null)
        {
            _icons[index].Visibility = Visibility.Collapsed;
            _names[index].Text = "空";
            return;
        }

        _icons[index].Visibility = Visibility.Visible;
        _names[index].Text = entry.Name;
        if (entry.HasIcon)
        {
            _images[index].Source = entry.Icon;
            _images[index].Visibility = Visibility.Visible;
            _stars[index].Visibility = Visibility.Collapsed;
        }
        else
        {
            _images[index].Source = null;
            _images[index].Visibility = Visibility.Collapsed;
            _stars[index].Visibility = Visibility.Visible;
        }
    }

    private void Unhook(int index)
    {
        if (_bound[index] is null) return;
        _bound[index]!.PropertyChanged -= OnEntryChanged;
        _bound[index] = null;
    }

    private void RefreshCenter()
    {
        var shared = BadgePageViewModel.Shared;
        var blocked = Live && shared.StatusReady && !shared.CanUseBadges;
        _center.Text = blocked ? "未注入\n暂不可用" : Live ? "取消" : "轮盘";
        InvalidateArrange();
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Place(arrangeSize);
        return base.ArrangeOverride(arrangeSize);
    }

    private void Place(Size size)
    {
        if (size.Width < 20 || size.Height < 20) return;
        var center = new Point(size.Width / 2, size.Height / 2);
        var outer = Math.Min(size.Width, size.Height) * 0.46;
        var inner = Math.Min(size.Width, size.Height) * 0.16;
        var slice = Math.PI * 2 / WheelStore.SlotCount;
        var start = Origin();
        var radius = (inner + outer) / 2;
        for (var i = 0; i < WheelStore.SlotCount; i++)
        {
            var mid = start + (i + 0.5) * slice;
            var at = new Point(center.X + Math.Cos(mid) * radius, center.Y + Math.Sin(mid) * radius);
            var child = Children[i];
            if (child.Visibility != Visibility.Visible) continue;
            child.Measure(new Size(child is FrameworkElement element ? element.Width : 72, 80));
            SetLeft(child, at.X - child.DesiredSize.Width / 2);
            SetTop(child, at.Y - child.DesiredSize.Height / 2);
        }

        _center.Measure(new Size(_center.Width, 80));
        SetLeft(_center, center.X - _center.DesiredSize.Width / 2);
        SetTop(_center, center.Y - _center.DesiredSize.Height / 2);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        e.Effects = !Live && e.Data.GetDataPresent("sky-badge") ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    protected override void OnDrop(DragEventArgs e)
    {
        if (Live || !e.Data.GetDataPresent("sky-badge")) return;
        if (Hit(e.GetPosition(this)) is not int slot) return;
        WheelStore.SetSlot(slot, e.Data.GetData("sky-badge") as string);
        e.Handled = true;
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        if (Live) return;
        if (Hit(e.GetPosition(this)) is int slot)
        {
            WheelStore.SetSlot(slot, null);
            e.Handled = true;
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var hit = Hit(e.GetPosition(this));
        if (hit is null)
        {
            if (Live) CenterClicked?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (hit == -1)
        {
            CenterClicked?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
            return;
        }

        var shared = BadgePageViewModel.Shared;
        if (!Live || !shared.StatusReady || !shared.CanUseBadges) return;
        var id = WheelStore.SlotIds[hit.Value];
        if (!string.IsNullOrEmpty(id))
            SlotUsed?.Invoke(this, id);
        e.Handled = true;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size < 20) return;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var outer = size * 0.46;
        var inner = size * 0.16;
        var slice = Math.PI * 2 / WheelStore.SlotCount;
        var start = Origin();
        var line = new Pen(new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xD8)), 1);
        line.Freeze();

        for (var i = 0; i < WheelStore.SlotCount; i++)
        {
            var a0 = start + i * slice;
            var a1 = a0 + slice;
            drawingContext.DrawGeometry(Brushes.White, line, Sector(center, inner, outer, a0, a1));
            var entry = Find(WheelStore.SlotIds[i]);
            if (entry?.IsCooling == true)
            {
                var remain = 1 - entry.CooldownRatio;
                if (remain > 0.004)
                {
                    var edge = inner + (outer - inner) * remain;
                    var fill = new SolidColorBrush(Color.FromArgb(0x66, 0x3B, 0x82, 0xF6));
                    fill.Freeze();
                    drawingContext.DrawGeometry(fill, null, Sector(center, inner, edge, a0, a1));
                }
            }
        }

        drawingContext.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF4)), line, center, inner, inner);
    }

    private int? Hit(Point point)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var dx = point.X - center.X;
        var dy = point.Y - center.Y;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        var outer = size * 0.46;
        var inner = size * 0.16;
        if (dist <= inner) return -1;
        if (dist > outer) return null;
        var angle = Math.Atan2(dy, dx);
        var shifted = angle - Origin();
        if (shifted < 0) shifted += Math.PI * 2;
        return (int)(shifted / (Math.PI * 2 / WheelStore.SlotCount)) % WheelStore.SlotCount;
    }

    private static double Origin() => -Math.PI / 2 + WheelStore.RotationRadians;

    private static BadgeEntry? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return BadgePageViewModel.Shared.Items.FirstOrDefault(item => item.Id == id);
    }

    private static StreamGeometry Sector(Point center, double inner, double outer, double a0, double a1)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        var p0 = PointAt(center, outer, a0);
        var p1 = PointAt(center, outer, a1);
        var p2 = PointAt(center, inner, a1);
        var p3 = PointAt(center, inner, a0);
        context.BeginFigure(p0, true, true);
        context.ArcTo(p1, new Size(outer, outer), 0, a1 - a0 > Math.PI, SweepDirection.Clockwise, true, false);
        context.LineTo(p2, true, false);
        context.ArcTo(p3, new Size(inner, inner), 0, a1 - a0 > Math.PI, SweepDirection.Counterclockwise, true, false);
        geometry.Freeze();
        return geometry;
    }

    private static Point PointAt(Point center, double radius, double angle)
        => new(center.X + Math.Cos(angle) * radius, center.Y + Math.Sin(angle) * radius);
}
