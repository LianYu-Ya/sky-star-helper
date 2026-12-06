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

public partial class BadgePage : SmoothScrollPage
{
    public BadgePage()
    {
        InitializeComponent();
        PageScroll.SizeChanged += (_, _) => FitContentWidth();
        Loaded += (_, _) =>
        {
            FitContentWidth();
            var shared = BadgePageViewModel.Shared;
            shared.PropertyChanged -= OnViewModelChanged;
            shared.PropertyChanged += OnViewModelChanged;
            SyncSortArrow(false);
        };
        Unloaded += (_, _) => BadgePageViewModel.Shared.PropertyChanged -= OnViewModelChanged;
        var viewModel = BadgePageViewModel.Shared;
        DataContext = viewModel;
        viewModel.EditRequested += async (_, _) => await ShowEditDialogAsync(viewModel);
        viewModel.TrashRequested += async (_, _) => await ShowTrashDialogAsync(viewModel);
        viewModel.ManageGroupsRequested += async (_, _) => await ShowManageGroupsAsync(viewModel);
        viewModel.InjectPromptRequested += async (_, _) => await ShowInjectPromptAsync(viewModel);
        viewModel.ImportRequested += async (_, _) => await ShowImportDialogAsync(viewModel);
        viewModel.AddRequested += async (_, _) => await ShowAddDialogAsync(viewModel);
        BadgeList.PreviewMouseMove += (_, e) => UpdateDrag(e.GetPosition(BadgeList));
        BadgeList.PreviewMouseLeftButtonUp += (_, _) => EndDrag(commit: true);
        BadgeList.LostMouseCapture += (_, _) => EndDrag(commit: true);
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
    private BadgeEntry[]? _orderBeforeDrag;
    private DragGhostAdorner? _dragGhost;
    private bool _dragReady;
    private bool _dragging;

    private int? _pressedSortIndex;
    private bool _sortSelectionChanged;

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BadgePageViewModel.SortDescending) or nameof(BadgePageViewModel.SortIndex))
            SyncSortArrow(IsLoaded);
    }

    private void OnSortChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not BadgePageViewModel viewModel) return;
        if (sender is not ComboBox box || box.SelectedIndex < 0) return;
        if (box.SelectedIndex == viewModel.SortIndex) return;
        _sortSelectionChanged = true;
        viewModel.SortIndex = box.SelectedIndex;
        SyncSortArrow(true);
    }

    private void OnSortDirectionClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not BadgePageViewModel viewModel) return;
        viewModel.ToggleSortDirection();
        SyncSortArrow(true);
    }

    private double _sortArrowAngle;

    private void SyncSortArrow(bool animate)
    {
        if (DataContext is not BadgePageViewModel viewModel) return;
        var pointingDown = viewModel.SortDescending;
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
        if (pressed != viewModel.SortIndex) return;
        viewModel.ToggleSortDirection();
        SyncSortArrow(true);
    }

    private void OnBadgeDragStart(object sender, MouseButtonEventArgs e)
    {
        CancelPendingDrag();
        if (DataContext is not BadgePageViewModel { IsCustomSort: true } viewModel) return;
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        if (sender is not FrameworkElement row || row.DataContext is not BadgeEntry entry) return;
        _dragOrigin = e.GetPosition(BadgeList);
        _grabOffset = e.GetPosition(row);
        _dragBadge = entry;
        _dragRow = row;
        _orderBeforeDrag = viewModel.ItemsView.Cast<BadgeEntry>().ToArray();
        _dragReady = true;
    }

    private void OnBadgeDragMove(object sender, MouseEventArgs e) => UpdateDrag(e.GetPosition(BadgeList));

    private void UpdateDrag(Point mouse)
    {
        if (_dragReady && !_dragging && Mouse.LeftButton == MouseButtonState.Pressed && _dragBadge is not null)
        {
            if (Math.Abs(mouse.X - _dragOrigin.X) < 2 && Math.Abs(mouse.Y - _dragOrigin.Y) < 2) return;
            BeginDrag();
        }

        if (!_dragging || _dragBadge is null || DataContext is not BadgePageViewModel viewModel) return;
        _dragGhost?.MoveTo(new Point(mouse.X - _grabOffset.X, mouse.Y - _grabOffset.Y));
        ShiftToward(viewModel, mouse.Y);
        NudgeScroll();
    }

    private void BeginDrag()
    {
        if (_dragRow is null || _dragBadge is null) return;
        var image = Snapshot(_dragRow);
        _dragBadge.IsDragging = true;
        HoverTip.IsOpen = false;
        _tipClock.Stop();
        var layer = AdornerLayer.GetAdornerLayer(BadgeList);
        if (layer is not null && image is not null)
        {
            _dragGhost = new DragGhostAdorner(BadgeList, image, _dragRow.ActualWidth, _dragRow.ActualHeight);
            layer.Add(_dragGhost);
            _dragGhost.MoveTo(new Point(_dragOrigin.X - _grabOffset.X, _dragOrigin.Y - _grabOffset.Y));
        }

        _dragging = true;
        _dragReady = false;
        BadgeDrag.SetSuppressHover(BadgeList, true);
        Mouse.OverrideCursor = Cursors.SizeAll;
        BadgeList.CaptureMouse();
    }

    private void ShiftToward(BadgePageViewModel viewModel, double mouseY)
    {
        if (_dragBadge is null) return;
        BadgeEntry? target = null;
        var placeAfter = false;
        foreach (var entry in viewModel.ItemsView.Cast<BadgeEntry>())
        {
            if (ReferenceEquals(entry, _dragBadge)) continue;
            if (BadgeList.ItemContainerGenerator.ContainerFromItem(entry) is not FrameworkElement container) continue;
            var top = container.TranslatePoint(new Point(0, 0), BadgeList).Y;
            var middle = top + container.ActualHeight / 2;
            target = entry;
            placeAfter = mouseY >= middle;
            if (mouseY < middle) break;
        }

        if (target is null || _dragBadge is null) return;
        var before = CaptureVisualTops(viewModel);
        if (viewModel.ShiftBadge(_dragBadge, target, placeAfter))
            AnimateReorder(before);
    }

    private Dictionary<BadgeEntry, double> CaptureVisualTops(BadgePageViewModel viewModel)
    {
        var tops = new Dictionary<BadgeEntry, double>();
        foreach (var entry in viewModel.ItemsView.Cast<BadgeEntry>())
        {
            if (ReferenceEquals(entry, _dragBadge)) continue;
            if (BadgeList.ItemContainerGenerator.ContainerFromItem(entry) is FrameworkElement container)
                tops[entry] = container.TranslatePoint(new Point(0, 0), BadgeList).Y;
        }
        return tops;
    }

    private void AnimateReorder(Dictionary<BadgeEntry, double> before)
    {
        foreach (var entry in before.Keys)
            ResetRowOffset(entry);
        BadgeList.UpdateLayout();
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        ease.Freeze();
        var duration = TimeSpan.FromMilliseconds(180);
        foreach (var (entry, oldTop) in before)
        {
            if (BadgeList.ItemContainerGenerator.ContainerFromItem(entry) is not FrameworkElement container) continue;
            var delta = oldTop - container.TranslatePoint(new Point(0, 0), BadgeList).Y;
            if (Math.Abs(delta) < 1) continue;
            var transform = container.RenderTransform as TranslateTransform ?? new TranslateTransform();
            container.RenderTransform = transform;
            transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(delta, 0, duration)
            {
                EasingFunction = ease,
                FillBehavior = FillBehavior.Stop,
            });
        }
    }

    private void ResetRowOffset(BadgeEntry entry)
    {
        if (BadgeList.ItemContainerGenerator.ContainerFromItem(entry) is not FrameworkElement container) return;
        if (container.RenderTransform is not TranslateTransform transform) return;
        transform.BeginAnimation(TranslateTransform.YProperty, null);
        transform.Y = 0;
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
        _dragBadge = null;
        _dragRow = null;
        _orderBeforeDrag = null;
        if (badge is not null) badge.IsDragging = false;
        if (_dragGhost is not null)
        {
            AdornerLayer.GetAdornerLayer(BadgeList)?.Remove(_dragGhost);
            _dragGhost = null;
        }

        Mouse.OverrideCursor = null;
        BadgeDrag.SetSuppressHover(BadgeList, false);
        if (Mouse.Captured == BadgeList) BadgeList.ReleaseMouseCapture();
        if (!wasDragging || DataContext is not BadgePageViewModel viewModel) return;
        if (!commit && snapshot is not null)
        {
            foreach (var entry in snapshot) ResetRowOffset(entry);
            viewModel.RestoreBadgeOrder(snapshot);
            return;
        }

        viewModel.SaveBadgeOrder();
    }

    private void CancelPendingDrag()
    {
        _dragReady = false;
        _dragBadge = null;
        _dragRow = null;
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

    private void FitContentWidth()
    {
        var width = PageScroll.ActualWidth - 64;
        if (width < 320 || double.IsNaN(width) || double.IsInfinity(width)) return;
        ContentStack.Width = Math.Min(1120, width);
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

    private async Task ShowEditDialogAsync(BadgePageViewModel viewModel)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        while (true)
        {
            var editContent = new EditBadgeView { DataContext = viewModel };
            var showingHistory = false;
            var dialog = new ContentDialog(window.DialogHostControl)
            {
                Title = "编辑徽章",
                Content = editContent,
                PrimaryButtonText = "保存",
                SecondaryButtonText = "删除",
                CloseButtonText = "取消",
                PrimaryButtonAppearance = ControlAppearance.Primary,
                SecondaryButtonAppearance = ControlAppearance.Danger,
                DefaultButton = ContentDialogButton.Primary,
                DialogWidth = 420,
            };
            void OpenHistory(object? sender, EventArgs e)
            {
                if (showingHistory) return;
                showingHistory = true;
                dialog.Title = "更改历史";
                dialog.Content = new BadgeHistoryView { DataContext = viewModel };
                dialog.CloseButtonText = "返回";
                SetDialogButtonVisible(dialog, "PrimaryButton", false);
                SetDialogButtonVisible(dialog, "SecondaryButton", false);
            }
            void CloseHistory()
            {
                if (!showingHistory) return;
                showingHistory = false;
                dialog.Title = "编辑徽章";
                dialog.Content = editContent;
                dialog.CloseButtonText = "取消";
                SetDialogButtonVisible(dialog, "PrimaryButton", true);
                SetDialogButtonVisible(dialog, "SecondaryButton", true);
            }
            viewModel.HistoryRequested += OpenHistory;
            AttachFade(dialog, args =>
            {
                if (showingHistory)
                {
                    args.Cancel = true;
                    CloseHistory();
                    return;
                }
                if (args.Result == ContentDialogResult.Primary && !viewModel.SaveEdit())
                    args.Cancel = true;
            });
            ContentDialogResult result;
            try
            {
                result = await dialog.ShowAsync();
            }
            finally
            {
                viewModel.HistoryRequested -= OpenHistory;
            }
            if (result != ContentDialogResult.Secondary)
                break;
            if (await ConfirmDeleteAsync(window, viewModel))
                break;
        }

        viewModel.EndEdit();
    }

    private static void SetDialogButtonVisible(ContentDialog dialog, string name, bool visible)
    {
        if (FindNamedButton(dialog, name) is not { } button) return;
        if (visible)
            button.ClearValue(UIElement.VisibilityProperty);
        else
            button.Visibility = Visibility.Collapsed;
    }

    private async Task ShowAddDialogAsync(BadgePageViewModel viewModel)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        var dialog = new ContentDialog(window.DialogHostControl)
        {
            Title = "添加徽章",
            Content = new AddBadgeView { DataContext = viewModel },
            PrimaryButtonText = "添加",
            SecondaryButtonText = "批量导入",
            CloseButtonText = "取消",
            PrimaryButtonAppearance = ControlAppearance.Primary,
            SecondaryButtonAppearance = ControlAppearance.Secondary,
            DefaultButton = ContentDialogButton.Primary,
            DialogWidth = 440,
        };
        AttachFade(dialog, args =>
        {
            if (args.Result == ContentDialogResult.Primary && !viewModel.Add())
                args.Cancel = true;
        });
        void OnUrlChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(BadgePageViewModel.UrlAlreadyAdded))
                UpdateAddButton(dialog, viewModel);
        }
        viewModel.PropertyChanged += OnUrlChanged;
        dialog.Opened += (_, _) => UpdateAddButton(dialog, viewModel);
        ContentDialogResult result;
        try
        {
            result = await dialog.ShowAsync();
        }
        finally
        {
            viewModel.PropertyChanged -= OnUrlChanged;
        }
        if (result == ContentDialogResult.Secondary)
            await ShowImportDialogAsync(viewModel);
    }

    private static void UpdateAddButton(ContentDialog dialog, BadgePageViewModel viewModel)
    {
        dialog.ApplyTemplate();
        if (FindNamedButton(dialog, "PrimaryButton") is not { } button) return;
        button.IsEnabled = !viewModel.UrlAlreadyAdded;
        button.ToolTip = null;
    }

    private static Wpf.Ui.Controls.Button? FindNamedButton(DependencyObject root, string name)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is Wpf.Ui.Controls.Button button && button.Name == name) return button;
            var nested = FindNamedButton(child, name);
            if (nested is not null) return nested;
        }
        return null;
    }

    private async Task ShowImportDialogAsync(BadgePageViewModel viewModel)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        var dialog = new ContentDialog(window.DialogHostControl)
        {
            Title = "批量导入",
            Content = new ImportBadgeView { DataContext = viewModel },
            PrimaryButtonText = "导入",
            CloseButtonText = "取消",
            DialogWidth = 440,
        };
        AttachFade(dialog, args =>
        {
            if (args.Result == ContentDialogResult.Primary && !viewModel.CommitImport())
                args.Cancel = true;
        });
        await dialog.ShowAsync();
    }

    private async Task ShowInjectPromptAsync(BadgePageViewModel viewModel)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        var dialog = BuildInjectPrompt(window, viewModel);
        AttachFade(dialog);
        await dialog.ShowAsync();
    }

    internal static ContentDialog BuildInjectPrompt(MainWindow window, BadgePageViewModel viewModel)
    {
        var text = new System.Windows.Controls.TextBlock
        {
            Text = viewModel.InjectPromptMessage,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            Margin = new Thickness(0, 0, 0, 16),
        };
        var refresh = new Wpf.Ui.Controls.Button
        {
            Content = "刷新",
            Appearance = ControlAppearance.Secondary,
            Height = 34,
            Padding = new Thickness(12, 0, 12, 0),
            Icon = new SymbolIcon { Symbol = SymbolRegular.ArrowSync24, FontSize = 16 },
            FocusVisualStyle = null,
        };
        var inject = new Wpf.Ui.Controls.Button
        {
            Content = "注入",
            Appearance = ControlAppearance.Primary,
            Height = 34,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(8, 0, 0, 0),
            IsEnabled = viewModel.InjectPromptCanInject,
            Icon = new SymbolIcon { Symbol = SymbolRegular.PlugConnected24, FontSize = 16 },
            FocusVisualStyle = null,
        };
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        actions.Children.Add(refresh);
        actions.Children.Add(inject);
        var root = new StackPanel { Width = 380 };
        root.Children.Add(text);
        root.Children.Add(actions);
        var dialog = new ContentDialog(window.DialogHostControl)
        {
            Title = "注入",
            Content = root,
            CloseButtonText = "关闭",
            DialogWidth = 460,
        };
        refresh.Click += async (_, _) =>
        {
            refresh.IsEnabled = false;
            await viewModel.RefreshInjectPromptAsync();
            text.Text = viewModel.InjectPromptMessage;
            inject.IsEnabled = viewModel.InjectPromptCanInject;
            refresh.IsEnabled = true;
        };
        inject.Click += async (_, _) =>
        {
            inject.IsEnabled = false;
            await viewModel.PromptInjectModuleAsync();
            await viewModel.RefreshInjectPromptAsync();
            text.Text = viewModel.InjectPromptMessage;
            inject.IsEnabled = viewModel.InjectPromptCanInject;
            if (viewModel.CanUseBadges)
                dialog.Hide(ContentDialogResult.None);
        };
        return dialog;
    }

    private async Task ShowManageGroupsAsync(BadgePageViewModel viewModel)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        var list = new StackPanel();
        StackPanel browser = null!;
        System.Windows.Controls.TextBlock confirmText = null!;
        StackPanel confirm = null!;
        Wpf.Ui.Controls.Button confirmDelete = null!;
        var hint = new System.Windows.Controls.TextBlock
        {
            Opacity = 0.7,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 20,
        };
        var createBox = new Wpf.Ui.Controls.TextBox
        {
            Height = 40,
            Padding = new Thickness(8, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            PlaceholderText = "新分组名称",
            ClearButtonEnabled = false,
        };

        void Rebuild()
        {
            list.Children.Clear();
            var groups = viewModel.ListGroups();
            if (groups.Count == 0)
            {
                list.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = "还没有分组。",
                    Opacity = 0.7,
                    Margin = new Thickness(0, 4, 0, 8),
                });
                return;
            }

            foreach (var group in groups)
                list.Children.Add(BuildGroupRow(group, viewModel, hint, Rebuild, AskDelete));
        }

        var createRow = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        createRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        createRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(createBox, 0);
        var add = new Wpf.Ui.Controls.Button
        {
            Content = "新建",
            Appearance = ControlAppearance.Primary,
            Height = 36,
            Padding = new Thickness(12, 0, 12, 0),
            Margin = new Thickness(8, 0, 0, 0),
            FocusVisualStyle = null,
        };
        Grid.SetColumn(add, 1);
        add.Click += (_, _) =>
        {
            if (!viewModel.CreateGroup(createBox.Text, includeSelection: false))
            {
                hint.Text = string.IsNullOrWhiteSpace(createBox.Text) ? "请填写分组名称。" : "已经有同名分组。";
                return;
            }

            createBox.Text = string.Empty;
            hint.Text = string.Empty;
            Rebuild();
        };
        createRow.Children.Add(createBox);
        createRow.Children.Add(add);

        browser = new StackPanel();
        browser.Children.Add(hint);
        browser.Children.Add(new ScrollViewer
        {
            Content = list,
            MaxHeight = 320,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        });
        browser.Children.Add(createRow);

        confirmText = new System.Windows.Controls.TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            Margin = new Thickness(0, 8, 0, 16),
        };
        confirm = new StackPanel { Visibility = Visibility.Collapsed };
        var confirmActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        confirmDelete = new Wpf.Ui.Controls.Button
        {
            Content = "删除",
            Appearance = ControlAppearance.Primary,
            Height = 34,
            Padding = new Thickness(14, 0, 14, 0),
            FocusVisualStyle = null,
        };
        var confirmBack = new Wpf.Ui.Controls.Button
        {
            Content = "返回",
            Appearance = ControlAppearance.Secondary,
            Height = 34,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(8, 0, 0, 0),
            FocusVisualStyle = null,
        };
        confirmActions.Children.Add(confirmDelete);
        confirmActions.Children.Add(confirmBack);
        confirm.Children.Add(confirmText);
        confirm.Children.Add(confirmActions);
        confirmBack.Click += (_, _) =>
        {
            confirm.Visibility = Visibility.Collapsed;
            browser.Visibility = Visibility.Visible;
        };

        var root = new Grid { Width = 460 };
        root.Children.Add(browser);
        root.Children.Add(confirm);

        void AskDelete((string Id, string Name, int Count) group)
        {
            confirmText.Text = $"删除分组「{group.Name}」？徽章本身不会删除。";
            browser.Visibility = Visibility.Collapsed;
            confirm.Visibility = Visibility.Visible;
            confirmDelete.Click -= OnConfirmDelete;
            confirmDelete.Click += OnConfirmDelete;

            void OnConfirmDelete(object sender, RoutedEventArgs e)
            {
                confirmDelete.Click -= OnConfirmDelete;
                viewModel.DeleteGroup(group.Id);
                hint.Text = string.Empty;
                confirm.Visibility = Visibility.Collapsed;
                browser.Visibility = Visibility.Visible;
                Rebuild();
            }
        }

        Rebuild();
        var dialog = new ContentDialog(window.DialogHostControl)
        {
            Title = "分组管理",
            Content = root,
            CloseButtonText = "关闭",
            DialogWidth = 560,
        };
        AttachFade(dialog);
        await dialog.ShowAsync();
    }

    private static DockPanel BuildGroupRow(
        (string Id, string Name, int Count) group,
        BadgePageViewModel viewModel,
        System.Windows.Controls.TextBlock hint,
        Action rebuild,
        Action<(string Id, string Name, int Count)> askDelete)
    {
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4), LastChildFill = true };
        var nameHost = new Border { Margin = new Thickness(0, 0, 8, 0) };
        var name = new System.Windows.Controls.TextBlock
        {
            Text = group.Name,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        nameHost.Child = name;
        var count = new System.Windows.Controls.TextBlock
        {
            Text = $"{group.Count} 个",
            Opacity = 0.65,
            Margin = new Thickness(4, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var rename = new Wpf.Ui.Controls.Button
        {
            Content = "重命名",
            Appearance = ControlAppearance.Secondary,
            Height = 30,
            Padding = new Thickness(10, 0, 10, 0),
            FocusVisualStyle = null,
        };
        var delete = new Wpf.Ui.Controls.Button
        {
            Content = "删除",
            Appearance = ControlAppearance.Secondary,
            Height = 30,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(8, 0, 0, 0),
            FocusVisualStyle = null,
        };
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(rename);
        actions.Children.Add(delete);
        DockPanel.SetDock(actions, Dock.Right);
        DockPanel.SetDock(count, Dock.Right);
        rename.Click += (_, _) =>
        {
            var box = new Wpf.Ui.Controls.TextBox
            {
                Text = group.Name,
                Height = 40,
                MinWidth = 0,
                Padding = new Thickness(8, 0, 8, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ClearButtonEnabled = false,
            };
            nameHost.Child = box;
            nameHost.UpdateLayout();
            if (nameHost.ActualWidth > 1)
                box.Width = nameHost.ActualWidth;
            box.Focus();
            box.SelectAll();
            var done = false;
            void Finish()
            {
                if (done || nameHost.Child != box) return;
                done = true;
                if (!viewModel.RenameGroup(group.Id, box.Text))
                    hint.Text = string.IsNullOrWhiteSpace(box.Text) ? "请填写分组名称。" : "已经有同名分组。";
                else
                    hint.Text = string.Empty;
                rebuild();
            }
            box.KeyDown += (_, key) =>
            {
                if (key.Key != Key.Enter) return;
                key.Handled = true;
                Finish();
            };
            box.LostFocus += (_, _) => Finish();
        };
        delete.Click += (_, _) => askDelete(group);
        row.Children.Add(actions);
        row.Children.Add(count);
        row.Children.Add(nameHost);
        return row;
    }

    private async Task ShowTrashDialogAsync(BadgePageViewModel viewModel)
    {
        if (Window.GetWindow(this) is not MainWindow window) return;
        while (true)
        {
            var dialog = new ContentDialog(window.DialogHostControl)
            {
                Title = "最近删除",
                Content = new TrashBadgeView { DataContext = viewModel },
                CloseButtonText = "关闭",
                DialogWidth = 480,
            };
            AttachFade(dialog);
            void OnPurge(object? sender, EventArgs e) => dialog.Hide(ContentDialogResult.Secondary);
            viewModel.PurgeRequested += OnPurge;
            var result = await dialog.ShowAsync();
            viewModel.PurgeRequested -= OnPurge;
            if (result != ContentDialogResult.Secondary || viewModel.PendingPurge is null)
            {
                viewModel.CancelPurge();
                break;
            }
            var pending = viewModel.PendingPurge;
            if (!await ConfirmPurgeAsync(window, pending.Name))
            {
                viewModel.CancelPurge();
                continue;
            }
            viewModel.CompletePurge();
        }
    }

    private static async Task<bool> ConfirmPurgeAsync(MainWindow window, string name)
    {
        var ready = false;
        var confirm = new ContentDialog(window.DialogHostControl)
        {
            Title = "彻底删除",
            Content = $"确定彻底删除「{name}」？删除后不能恢复。",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            PrimaryButtonAppearance = ControlAppearance.Secondary,
            DialogWidth = 420,
        };
        AttachFade(confirm, args =>
        {
            if (args.Result == ContentDialogResult.Primary && !ready)
                args.Cancel = true;
        });
        confirm.Opened += (_, _) =>
            confirm.Dispatcher.BeginInvoke(
                () => AttachDeleteCooldown(confirm, () => ready = true, 5),
                DispatcherPriority.Loaded);
        return await confirm.ShowAsync() == ContentDialogResult.Primary;
    }

    private static async Task<bool> ConfirmDeleteAsync(MainWindow window, BadgePageViewModel viewModel)
    {
        var ready = false;
        var confirm = new ContentDialog(window.DialogHostControl)
        {
            Title = "删除徽章",
            Content = $"确定删除「{viewModel.EditName}」？删除后进入最近删除，可在最近删除恢复。",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            PrimaryButtonAppearance = ControlAppearance.Secondary,
            DialogWidth = 420,
        };
        AttachFade(confirm, args =>
        {
            if (args.Result == ContentDialogResult.Primary && !ready)
                args.Cancel = true;
        });
        confirm.Opened += (_, _) =>
            confirm.Dispatcher.BeginInvoke(() => AttachDeleteCooldown(confirm, () => ready = true, 3), DispatcherPriority.Loaded);
        if (await confirm.ShowAsync() != ContentDialogResult.Primary)
            return false;
        viewModel.DeleteEdit();
        return true;
    }

    private static void AttachFade(ContentDialog dialog, Action<ContentDialogClosingEventArgs>? gate = null)
    {
        dialog.Opacity = 0;
        var mask = FindMask(dialog);
        if (mask is not null) mask.Opacity = 0;

        dialog.Opened += (_, _) =>
        {
            dialog.Dispatcher.BeginInvoke(() => FadeTogether(dialog, 0, 1, 180, EasingMode.EaseOut), DispatcherPriority.Render);
        };

        var finishing = false;
        dialog.Closing += (_, args) =>
        {
            if (finishing) return;
            gate?.Invoke(args);
            if (args.Cancel) return;
            args.Cancel = true;
            finishing = true;
            var result = args.Result;
            FadeTogether(dialog, 1, 0, 140, EasingMode.EaseIn, () => dialog.Hide(result));
        };
    }

    private static void FadeTogether(ContentDialog dialog, double from, double to, int milliseconds, EasingMode easing, Action? completed = null)
    {
        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = easing },
            FillBehavior = FillBehavior.HoldEnd,
        };
        if (completed is not null)
            animation.Completed += (_, _) => dialog.Dispatcher.BeginInvoke(completed);
        dialog.BeginAnimation(UIElement.OpacityProperty, animation);

        var mask = FindMask(dialog);
        if (mask is null) return;
        mask.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = easing },
            FillBehavior = FillBehavior.HoldEnd,
        });
    }

    private static FrameworkElement? FindMask(ContentDialog dialog)
    {
        if (dialog.DialogHostEx is not System.Windows.Controls.Control host) return null;
        host.ApplyTemplate();
        return host.Template?.FindName("MaskLayer", host) as FrameworkElement;
    }

    private static void AttachDeleteCooldown(ContentDialog confirm, Action ready, int seconds)
    {
        var button = FindLabeledButton(confirm, "删除") ?? FindLabeledButton(confirm.Parent ?? confirm, "删除");
        if (button is null)
        {
            _ = EnableAfterDelay(confirm, null, ready, seconds);
            return;
        }

        button.IsHitTestVisible = false;
        var layer = AdornerLayer.GetAdornerLayer(button);
        if (layer is null)
        {
            _ = EnableAfterDelay(confirm, button, ready, seconds);
            return;
        }

        var adorner = new CooldownAdorner(button);
        layer.Add(adorner);
        var animation = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(seconds))
        {
            FillBehavior = FillBehavior.HoldEnd,
        };
        animation.Completed += (_, _) =>
        {
            ready();
            confirm.PrimaryButtonAppearance = ControlAppearance.Danger;
            button.IsHitTestVisible = true;
            layer.Remove(adorner);
        };
        adorner.BeginAnimation(CooldownAdorner.ProgressProperty, animation);
    }

    private static async Task EnableAfterDelay(ContentDialog confirm, Wpf.Ui.Controls.Button? button, Action ready, int seconds)
    {
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        ready();
        confirm.PrimaryButtonAppearance = ControlAppearance.Danger;
        if (button is not null) button.IsHitTestVisible = true;
    }

    private static Wpf.Ui.Controls.Button? FindLabeledButton(DependencyObject root, string label)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Wpf.Ui.Controls.Button button && button.Content?.ToString() == label)
                return button;
            var nested = FindLabeledButton(child, label);
            if (nested is not null) return nested;
        }
        return null;
    }

    private sealed class CooldownAdorner : Adorner
    {
        public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
            nameof(Progress),
            typeof(double),
            typeof(CooldownAdorner),
            new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly SolidColorBrush Fill = CreateFill();

        public CooldownAdorner(UIElement adorned) : base(adorned) => IsHitTestVisible = false;

        public double Progress
        {
            get => (double)GetValue(ProgressProperty);
            set => SetValue(ProgressProperty, value);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            var size = AdornedElement.RenderSize;
            var width = size.Width * Math.Clamp(Progress, 0, 1);
            if (width <= 0 || size.Height <= 0) return;
            drawingContext.PushClip(new RectangleGeometry(new Rect(size), 4, 4));
            drawingContext.DrawRectangle(Fill, null, new Rect(0, 0, width, size.Height));
            drawingContext.Pop();
        }

        private static SolidColorBrush CreateFill()
        {
            var brush = new SolidColorBrush(Color.FromArgb(128, 214, 128, 124));
            brush.Freeze();
            return brush;
        }
    }
}
