using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
        Loaded += (_, _) => FitContentWidth();
        var viewModel = new BadgePageViewModel();
        DataContext = viewModel;
        viewModel.EditRequested += async (_, _) => await ShowEditDialogAsync(viewModel);
        viewModel.TrashRequested += async (_, _) => await ShowTrashDialogAsync(viewModel);
        viewModel.ImportRequested += async (_, _) => await ShowImportDialogAsync(viewModel);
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
            var dialog = new ContentDialog(window.DialogHostControl)
            {
                Title = "编辑徽章",
                Content = new EditBadgeView { DataContext = viewModel },
                PrimaryButtonText = "保存",
                SecondaryButtonText = "删除",
                CloseButtonText = "取消",
                PrimaryButtonAppearance = ControlAppearance.Primary,
                SecondaryButtonAppearance = ControlAppearance.Danger,
                DefaultButton = ContentDialogButton.Primary,
                DialogWidth = 420,
            };
            AttachFade(dialog, args =>
            {
                if (args.Result == ContentDialogResult.Primary && !viewModel.SaveEdit())
                    args.Cancel = true;
            });
            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Secondary)
                break;
            if (await ConfirmDeleteAsync(window, viewModel))
                break;
        }

        viewModel.EndEdit();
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
