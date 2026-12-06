using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SkyBadge.Controls;
using SkyBadge.Models;
using SkyBadge.ViewModels;
using Wpf.Ui.Controls;

namespace SkyBadge.Pages;

public partial class BadgeListPage : SmoothScrollPage
{
    public BadgeListPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            var shared = BadgePageViewModel.Shared;
            shared.PropertyChanged -= OnViewModelChanged;
            shared.PropertyChanged += OnViewModelChanged;
            SyncSortArrow(false);
        };
        Unloaded += (_, _) => BadgePageViewModel.Shared.PropertyChanged -= OnViewModelChanged;
        var viewModel = BadgePageViewModel.Shared;
        DataContext = viewModel;
        viewModel.CreateGroupRequested += async (_, _) => await ShowCreateGroupAsync(viewModel);
        viewModel.AssignGroupsRequested += async (_, _) => await ShowAssignGroupsAsync(viewModel);
        viewModel.InjectPromptRequested += async (_, _) => await ShowInjectPromptAsync(viewModel);
        BadgeList.PreviewMouseMove += (_, e) => UpdateDrag(e.GetPosition(BadgeList));
        BadgeList.PreviewMouseLeftButtonUp += (_, _) => EndDrag(commit: true);
        BadgeList.LostMouseCapture += (_, _) => EndDrag(commit: true);
        BadgeGrid.PreviewMouseMove += (_, e) => UpdateDrag(e.GetPosition(BadgeGrid));
        BadgeGrid.PreviewMouseLeftButtonUp += (_, _) => EndDrag(commit: true);
        BadgeGrid.LostMouseCapture += (_, _) => EndDrag(commit: true);
        PreviewKeyDown += (_, e) =>
        {
            if (!_dragging || e.Key != Key.Escape) return;
            EndDrag(commit: false);
            e.Handled = true;
        };
    }

    private Point _dragOrigin;
    private Point _grabOffset;
    private BadgeEntry? _dragBadge;
    private FrameworkElement? _dragRow;
    private ItemsControl? _dragHost;
    private bool _dragAcross;
    private BadgeEntry[]? _orderBeforeDrag;
    private DragGhostAdorner? _dragGhost;
    private bool _dragReady;
    private bool _dragging;

    private int? _pressedSortIndex;
    private bool _sortSelectionChanged;
    private double _sortArrowAngle;

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BadgePageViewModel.ListSortDescending) or nameof(BadgePageViewModel.ListSortIndex))
            SyncSortArrow(IsLoaded);
    }

    private void OnSortChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not BadgePageViewModel viewModel) return;
        if (sender is not ComboBox box || box.SelectedIndex < 0) return;
        if (box.SelectedIndex == viewModel.ListSortIndex) return;
        _sortSelectionChanged = true;
        viewModel.ListSortIndex = box.SelectedIndex;
        SyncSortArrow(true);
    }

    private void OnSortDirectionClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not BadgePageViewModel viewModel) return;
        viewModel.ToggleListSortDirection();
        SyncSortArrow(true);
    }

    private void SyncSortArrow(bool animate)
    {
        if (DataContext is not BadgePageViewModel viewModel) return;
        var pointingDown = viewModel.ListSortDescending;
        if (!animate)
        {
            _sortArrowAngle = pointingDown ? -180d : 0d;
            SortArrowRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            SortArrowRotate.Angle = _sortArrowAngle;
            return;
        }

        var turned = ((_sortArrowAngle % 360) + 360) % 360;
        var currentlyDown = turned is >= 90 and < 270;
        if (currentlyDown == pointingDown) return;
        _sortArrowAngle -= 180;
        SortArrowRotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation
        {
            To = _sortArrowAngle,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }

    private void OnSortDropDownOpened(object sender, EventArgs e)
    {
        _pressedSortIndex = null;
        _sortSelectionChanged = false;
    }

    private void OnSortItemPressed(object sender, MouseButtonEventArgs e)
    {
        if (sender is ComboBoxItem { Tag: string tag } && int.TryParse(tag, out var index))
            _pressedSortIndex = index;
    }

    private void OnSortDropDownClosed(object sender, EventArgs e)
    {
        var pressed = _pressedSortIndex;
        var changed = _sortSelectionChanged;
        _pressedSortIndex = null;
        _sortSelectionChanged = false;
        if (changed || pressed is null || DataContext is not BadgePageViewModel viewModel) return;
        if (pressed != viewModel.ListSortIndex) return;
        viewModel.ToggleListSortDirection();
        SyncSortArrow(true);
    }

    private void OnBadgePress(object sender, MouseButtonEventArgs e)
    {
        if (_dragging || IsInsideButton(e.OriginalSource as DependencyObject)) return;
        if (DataContext is not BadgePageViewModel viewModel) return;
        if (sender is not FrameworkElement row || row.DataContext is not BadgeEntry entry) return;
        if (viewModel.IsMultiSelect)
            entry.IsSelected = !entry.IsSelected;
        else
            viewModel.SelectOnly(entry);
        if (FindWash(row) is Border wash)
        {
            wash.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(entry.IsSelected ? 1 : 0, TimeSpan.FromMilliseconds(200))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop,
            });
        }
    }

    private static Border? FindWash(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is Border { Tag: "SelectWash" } wash) return wash;
            var nested = FindWash(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private void OnBadgeDragStart(object sender, MouseButtonEventArgs e)
    {
        CancelPendingDrag();
        if (DataContext is not BadgePageViewModel { IsListCustomSort: true, IsMultiSelect: false } viewModel) return;
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        if (sender is not FrameworkElement row || row.DataContext is not BadgeEntry entry) return;
        _dragHost = FindHost(row);
        if (_dragHost is null) return;
        _dragAcross = ReferenceEquals(_dragHost, BadgeGrid);
        _dragOrigin = e.GetPosition(_dragHost);
        _grabOffset = e.GetPosition(row);
        _dragBadge = entry;
        _dragRow = row;
        _orderBeforeDrag = viewModel.ListPageView.Cast<BadgeEntry>().ToArray();
        _dragReady = true;
    }

    private void OnBadgeDragMove(object sender, MouseEventArgs e)
    {
        var host = _dragHost ?? FindHost(sender as DependencyObject);
        if (host is null) return;
        UpdateDrag(e.GetPosition(host));
    }

    private void UpdateDrag(Point mouse)
    {
        if (_dragReady && !_dragging && Mouse.LeftButton == MouseButtonState.Pressed && _dragBadge is not null)
        {
            if (Math.Abs(mouse.X - _dragOrigin.X) < 2 && Math.Abs(mouse.Y - _dragOrigin.Y) < 2) return;
            BeginDrag();
        }

        if (!_dragging || _dragBadge is null || _dragHost is null || DataContext is not BadgePageViewModel viewModel) return;
        _dragGhost?.MoveTo(new Point(mouse.X - _grabOffset.X, mouse.Y - _grabOffset.Y));
        ShiftToward(viewModel, mouse);
        NudgeScroll();
    }

    private void BeginDrag()
    {
        if (_dragRow is null || _dragBadge is null || _dragHost is null) return;
        var image = Snapshot(_dragRow);
        _dragBadge.IsDragging = true;
        var layer = AdornerLayer.GetAdornerLayer(_dragHost);
        if (layer is not null && image is not null)
        {
            _dragGhost = new DragGhostAdorner(_dragHost, image, _dragRow.ActualWidth, _dragRow.ActualHeight);
            layer.Add(_dragGhost);
            _dragGhost.MoveTo(new Point(_dragOrigin.X - _grabOffset.X, _dragOrigin.Y - _grabOffset.Y));
        }

        _dragging = true;
        _dragReady = false;
        BadgeDrag.SetSuppressHover(_dragHost, true);
        Mouse.OverrideCursor = Cursors.SizeAll;
        _dragHost.CaptureMouse();
    }

    private void ShiftToward(BadgePageViewModel viewModel, Point mouse)
    {
        if (_dragBadge is null || _dragHost is null) return;
        BadgeEntry? target = null;
        var placeAfter = false;
        foreach (var entry in viewModel.ListPageView.Cast<BadgeEntry>())
        {
            if (ReferenceEquals(entry, _dragBadge)) continue;
            if (_dragHost.ItemContainerGenerator.ContainerFromItem(entry) is not FrameworkElement container) continue;
            var origin = container.TranslatePoint(new Point(0, 0), _dragHost);
            var bounds = new Rect(origin, container.RenderSize);
            var center = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            var before = _dragAcross
                ? mouse.Y < center.Y - bounds.Height * 0.35 || (Math.Abs(mouse.Y - center.Y) < bounds.Height * 0.6 && mouse.X < center.X)
                : mouse.Y < center.Y;
            if (before)
            {
                target = entry;
                placeAfter = false;
                break;
            }

            target = entry;
            placeAfter = true;
        }

        if (target is null || _dragBadge is null) return;
        var spots = CaptureSpots(viewModel);
        if (viewModel.ShiftListBadge(_dragBadge, target, placeAfter))
            AnimateReorder(spots);
    }

    private Dictionary<BadgeEntry, Point> CaptureSpots(BadgePageViewModel viewModel)
    {
        var spots = new Dictionary<BadgeEntry, Point>();
        if (_dragHost is null) return spots;
        foreach (var entry in viewModel.ListPageView.Cast<BadgeEntry>())
        {
            if (ReferenceEquals(entry, _dragBadge)) continue;
            if (_dragHost.ItemContainerGenerator.ContainerFromItem(entry) is FrameworkElement container)
                spots[entry] = container.TranslatePoint(new Point(0, 0), _dragHost);
        }
        return spots;
    }

    private void AnimateReorder(Dictionary<BadgeEntry, Point> before)
    {
        if (_dragHost is null) return;
        foreach (var entry in before.Keys)
            ResetRowOffset(entry);
        _dragHost.UpdateLayout();
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        ease.Freeze();
        var duration = TimeSpan.FromMilliseconds(180);
        foreach (var (entry, oldSpot) in before)
        {
            if (_dragHost.ItemContainerGenerator.ContainerFromItem(entry) is not FrameworkElement container) continue;
            var now = container.TranslatePoint(new Point(0, 0), _dragHost);
            var dx = oldSpot.X - now.X;
            var dy = oldSpot.Y - now.Y;
            if (Math.Abs(dx) < 1 && Math.Abs(dy) < 1) continue;
            var transform = container.RenderTransform as TranslateTransform ?? new TranslateTransform();
            container.RenderTransform = transform;
            transform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(dx, 0, duration)
            {
                EasingFunction = ease,
                FillBehavior = FillBehavior.Stop,
            });
            transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, 0, duration)
            {
                EasingFunction = ease,
                FillBehavior = FillBehavior.Stop,
            });
        }
    }

    private void ResetRowOffset(BadgeEntry entry)
    {
        if (_dragHost?.ItemContainerGenerator.ContainerFromItem(entry) is not FrameworkElement container) return;
        if (container.RenderTransform is not TranslateTransform transform) return;
        transform.BeginAnimation(TranslateTransform.XProperty, null);
        transform.BeginAnimation(TranslateTransform.YProperty, null);
        transform.X = 0;
        transform.Y = 0;
    }

    private static ItemsControl? FindHost(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ItemsControl host) return host;
            source = VisualTreeHelper.GetParent(source);
        }
        return null;
    }

    private void NudgeScroll()
    {
        var point = Mouse.GetPosition(PageScroll);
        const double edge = 48;
        if (point.Y < edge) PageScroll.Nudge(-16);
        else if (point.Y > PageScroll.ActualHeight - edge) PageScroll.Nudge(16);
    }

    private void EndDrag(bool commit)
    {
        if (!_dragging && !_dragReady)
        {
            CancelPendingDrag();
            return;
        }

        var badge = _dragBadge;
        var snapshot = _orderBeforeDrag;
        var wasDragging = _dragging;
        _dragging = false;
        _dragReady = false;
        var host = _dragHost;
        _dragBadge = null;
        _dragRow = null;
        _dragHost = null;
        _orderBeforeDrag = null;
        if (badge is not null) badge.IsDragging = false;
        if (_dragGhost is not null)
        {
            if (host is not null) AdornerLayer.GetAdornerLayer(host)?.Remove(_dragGhost);
            _dragGhost = null;
        }

        Mouse.OverrideCursor = null;
        if (host is not null)
        {
            BadgeDrag.SetSuppressHover(host, false);
            if (Mouse.Captured == host) host.ReleaseMouseCapture();
        }
        if (!wasDragging || DataContext is not BadgePageViewModel viewModel) return;
        if (!commit && snapshot is not null)
        {
            _dragHost = host;
            foreach (var entry in snapshot) ResetRowOffset(entry);
            _dragHost = null;
            viewModel.RestoreListOrder(snapshot);
            return;
        }

        viewModel.SaveListOrder();
    }

    private void CancelPendingDrag()
    {
        _dragReady = false;
        _dragBadge = null;
        _dragRow = null;
        _dragHost = null;
        _orderBeforeDrag = null;
    }

    private static ImageSource? Snapshot(FrameworkElement element)
    {
        var width = element.ActualWidth;
        var height = element.ActualHeight;
        if (width < 1 || height < 1) return null;
        var dpi = VisualTreeHelper.GetDpi(element);
        var bitmap = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(width * dpi.DpiScaleX)),
            Math.Max(1, (int)Math.Ceiling(height * dpi.DpiScaleY)),
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        bitmap.Render(element);
        bitmap.Freeze();
        return bitmap;
    }

    private sealed class DragGhostAdorner : Adorner
    {
        private readonly ImageSource _image;
        private readonly double _width;
        private readonly double _height;
        private Point _topLeft;

        public DragGhostAdorner(UIElement adorned, ImageSource image, double width, double height)
            : base(adorned)
        {
            _image = image;
            _width = width;
            _height = height;
            IsHitTestVisible = false;
        }

        public void MoveTo(Point topLeft)
        {
            _topLeft = topLeft;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            var rect = new Rect(_topLeft, new Size(_width, _height));
            drawingContext.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromArgb(48, 0, 0, 0)),
                null,
                new Rect(rect.X + 1, rect.Y + 4, rect.Width, rect.Height),
                8,
                8);
            drawingContext.DrawImage(_image, rect);
        }
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase) return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }

    private FrameworkElement? _tipSource;
    private bool _tipIsDuration;
    private readonly DispatcherTimer _tipClock = new() { Interval = TimeSpan.FromMilliseconds(200) };

    private void OnDurationTipMove(object sender, MouseEventArgs e) => MoveHoverTip(sender, e, true);

    private void OnCooldownTipMove(object sender, MouseEventArgs e) => MoveHoverTip(sender, e, false);

    private void MoveHoverTip(object sender, MouseEventArgs e, bool duration)
    {
        if (sender is not FrameworkElement element || element.DataContext is not BadgeEntry entry)
        {
            HideHoverTip(sender, e);
            return;
        }

        var text = duration ? entry.DurationTip : entry.CooldownTip;
        if (string.IsNullOrEmpty(text) || Window.GetWindow(this) is not Window window)
        {
            HideHoverTip(sender, e);
            return;
        }

        _tipSource = element;
        _tipIsDuration = duration;
        var point = e.GetPosition(window);
        HoverTip.PlacementTarget = window;
        HoverTip.Placement = PlacementMode.Relative;
        HoverTip.HorizontalOffset = point.X + 14;
        HoverTip.VerticalOffset = point.Y + 18;
        HoverTipText.Text = text;
        HoverTip.IsOpen = true;
        if (!_tipClock.IsEnabled)
        {
            _tipClock.Tick -= RefreshHoverTip;
            _tipClock.Tick += RefreshHoverTip;
            _tipClock.Start();
        }
    }

    private void RefreshHoverTip(object? sender, EventArgs e)
    {
        if (!HoverTip.IsOpen || _tipSource?.DataContext is not BadgeEntry entry)
        {
            HoverTip.IsOpen = false;
            _tipClock.Stop();
            return;
        }

        var text = _tipIsDuration ? entry.DurationTip : entry.CooldownTip;
        if (string.IsNullOrEmpty(text))
        {
            HoverTip.IsOpen = false;
            _tipClock.Stop();
            return;
        }

        HoverTipText.Text = text;
    }

    private void HideHoverTip(object sender, MouseEventArgs e)
    {
        _tipSource = null;
        HoverTip.IsOpen = false;
        _tipClock.Stop();
    }

    private async Task ShowInjectPromptAsync(BadgePageViewModel viewModel)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        await BadgePage.BuildInjectPrompt(window, viewModel).ShowAsync();
    }

    private async Task ShowCreateGroupAsync(BadgePageViewModel viewModel)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        var box = new Wpf.Ui.Controls.TextBox
        {
            Height = 36,
            Width = 420,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            PlaceholderText = "分组名称",
            ClearButtonEnabled = false,
        };
        var dialog = new ContentDialog(window.DialogHostControl)
        {
            Title = "新建分组",
            Content = box,
            PrimaryButtonText = "创建",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary,
            DialogWidth = 480,
        };
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(box.Text))
            viewModel.CreateGroup(box.Text);
    }

    private async Task ShowAssignGroupsAsync(BadgePageViewModel viewModel)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        var options = viewModel.GroupMembershipOptions();
        if (options.Count == 0) return;
        var panel = new StackPanel();
        panel.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = "可以同时勾选多个分组。",
            Margin = new Thickness(0, 0, 0, 8),
            Opacity = 0.7,
        });
        var boxes = new List<(string Id, System.Windows.Controls.CheckBox Box)>();
        foreach (var option in options)
        {
            var box = new System.Windows.Controls.CheckBox
            {
                Content = option.Name,
                IsChecked = option.Checked,
                Margin = new Thickness(0, 4, 0, 4),
            };
            boxes.Add((option.Id, box));
            panel.Children.Add(box);
        }
        var dialog = new ContentDialog(window.DialogHostControl)
        {
            Title = "放入分组",
            Content = new ScrollViewer { Content = panel, MaxHeight = 320 },
            PrimaryButtonText = "确定",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary,
            DialogWidth = 360,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        viewModel.SetSelectionGroups(boxes.Where(item => item.Box.IsChecked == true).Select(item => item.Id).ToList());
    }
}
