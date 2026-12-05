using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace SkyBadge.Controls;

/// <summary>
/// 左侧选中蓝条从当前项平移到下一项，菜单文字本身不动。
/// </summary>
internal sealed class SelectionIndicator
{
    private const double DurationMs = 340;

    private readonly NavigationView _owner;
    private SelectionBarAdorner? _adorner;
    private NavigationViewItem? _item;
    private bool _placed;
    private int _misses;

    public SelectionIndicator(NavigationView owner)
    {
        _owner = owner;
    }

    public void MoveTo(NavigationViewItem item, bool animate)
    {
        if (animate && ReferenceEquals(_item, item) && _placed) return;
        _item = item;
        _misses = 0;
        _owner.Dispatcher.BeginInvoke(() => Apply(item, animate), DispatcherPriority.Render);
    }

    public void Refresh()
    {
        if (_item is not null) MoveTo(_item, false);
    }

    private void Apply(NavigationViewItem item, bool animate)
    {
        if (!ReferenceEquals(_item, item)) return;

        var source = FindRectangle(item);
        if (source is null || source.RenderSize.Width < 0.5 || source.RenderSize.Height < 0.5)
        {
            if (_misses >= 6) return;
            _misses++;
            _owner.Dispatcher.BeginInvoke(() => Apply(item, animate), DispatcherPriority.ContextIdle);
            return;
        }

        var layer = AdornerLayer.GetAdornerLayer(_owner);
        if (layer is null) return;

        Rect bounds;
        try
        {
            bounds = source.TransformToAncestor(_owner)
                .TransformBounds(new Rect(source.RenderSize));
        }
        catch (InvalidOperationException)
        {
            if (_misses >= 6) return;
            _misses++;
            _owner.Dispatcher.BeginInvoke(() => Apply(item, animate), DispatcherPriority.ContextIdle);
            return;
        }

        _misses = 0;
        HideBuiltInBars(_owner);
        if (_adorner is null)
        {
            _adorner = new SelectionBarAdorner(_owner);
            layer.Add(_adorner);
        }
        var fill = source.Fill;
        if (fill is { IsFrozen: false }) fill = fill.CloneCurrentValue();
        _adorner.Move(bounds, source.RadiusX, source.RadiusY, fill,
            animate && _placed && SystemParameters.ClientAreaAnimation);
        _placed = true;
    }

    private static void HideBuiltInBars(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Rectangle rectangle && rectangle.Name == "ActiveRectangle")
            {
                rectangle.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(1))
                {
                    FillBehavior = FillBehavior.HoldEnd,
                });
            }

            HideBuiltInBars(child);
        }
    }

    private static Rectangle? FindRectangle(DependencyObject root)
    {
        if (root is Rectangle rectangle && rectangle.Name == "ActiveRectangle") return rectangle;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var found = FindRectangle(VisualTreeHelper.GetChild(root, i));
            if (found is not null) return found;
        }

        return null;
    }

    private sealed class SelectionBarAdorner : Adorner
    {
        private readonly Rectangle _bar = new()
        {
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };

        private readonly TranslateTransform _shift = new();
        private double _x;
        private double _y;

        public SelectionBarAdorner(UIElement adorned) : base(adorned)
        {
            IsHitTestVisible = false;
            _bar.RenderTransform = _shift;
            AddVisualChild(_bar);
        }

        public void Move(Rect bounds, double radiusX, double radiusY, Brush? fill, bool animate)
        {
            _bar.RadiusX = radiusX;
            _bar.RadiusY = radiusY;
            if (fill is not null) _bar.Fill = fill;

            var fromX = _x + _shift.X;
            var fromY = _y + _shift.Y;
            var fromWidth = _bar.Width;
            var fromHeight = _bar.Height;

            _shift.BeginAnimation(TranslateTransform.XProperty, null);
            _shift.BeginAnimation(TranslateTransform.YProperty, null);
            _bar.BeginAnimation(WidthProperty, null);
            _bar.BeginAnimation(HeightProperty, null);
            _shift.X = 0;
            _shift.Y = 0;

            _x = bounds.X;
            _y = bounds.Y;
            _bar.Width = bounds.Width;
            _bar.Height = bounds.Height;
            InvalidateArrange();

            if (!animate) return;

            var duration = TimeSpan.FromMilliseconds(DurationMs);
            _shift.X = fromX - bounds.X;
            _shift.Y = fromY - bounds.Y;
            _shift.BeginAnimation(TranslateTransform.XProperty, Glide(_shift.X, 0, duration));
            _shift.BeginAnimation(TranslateTransform.YProperty, Glide(_shift.Y, 0, duration));
            if (!double.IsNaN(fromWidth) && Math.Abs(fromWidth - bounds.Width) > 0.5)
                _bar.BeginAnimation(WidthProperty, Glide(fromWidth, bounds.Width, duration));
            if (!double.IsNaN(fromHeight) && Math.Abs(fromHeight - bounds.Height) > 0.5)
                _bar.BeginAnimation(HeightProperty, Glide(fromHeight, bounds.Height, duration));
        }

        /// <summary>
        /// 起步就有速度，后半段慢慢收住。没有先停一下再匀速走的那一段。
        /// </summary>
        private static DoubleAnimationUsingKeyFrames Glide(double from, double to, TimeSpan duration)
        {
            var frames = new DoubleAnimationUsingKeyFrames
            {
                Duration = duration,
                FillBehavior = FillBehavior.HoldEnd,
            };
            frames.KeyFrames.Add(new LinearDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            frames.KeyFrames.Add(new SplineDoubleKeyFrame(to, KeyTime.FromTimeSpan(duration))
            {
                KeySpline = new KeySpline(0.16, 0.84, 0.22, 1),
            });
            return frames;
        }

        protected override int VisualChildrenCount => 1;

        protected override Visual GetVisualChild(int index) => _bar;

        protected override Size MeasureOverride(Size constraint)
        {
            var width = double.IsNaN(_bar.Width) ? 0 : _bar.Width;
            var height = double.IsNaN(_bar.Height) ? 0 : _bar.Height;
            _bar.Measure(new Size(width, height));
            return AdornedElement.RenderSize;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var width = double.IsNaN(_bar.Width) ? 0 : _bar.Width;
            var height = double.IsNaN(_bar.Height) ? 0 : _bar.Height;
            _bar.Arrange(new Rect(_x, _y, width, height));
            return finalSize;
        }
    }
}
