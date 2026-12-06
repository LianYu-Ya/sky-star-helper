using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SkyBadge.Controls;
using SkyBadge.Services;
using SkyBadge.ViewModels;
using Wpf.Ui.Controls;

namespace SkyBadge.Pages;

public partial class SettingsPage : SmoothScrollPage
{
    public SettingsPage()
    {
        InitializeComponent();
        var viewModel = new SettingsPageViewModel();
        DataContext = viewModel;
        viewModel.DebugConfirmRequested += async (_, _) =>
        {
            if (await ConfirmDebugAsync())
                viewModel.EnableDebug();
        };
    }

    private void CaptureWheelHotkey(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        if (DataContext is not SettingsPageViewModel viewModel) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;
        if (key is Key.Escape or Key.Back or Key.Delete)
        {
            viewModel.ApplyWheelHotkey(string.Empty);
            return;
        }

        var modifiers = Keyboard.Modifiers;
        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
            return;
        viewModel.ApplyWheelHotkey(HotkeyGesture.Format(modifiers, key));
    }

    private async Task<bool> ConfirmDebugAsync()
    {
        if (Window.GetWindow(this) is not MainWindow window) return false;
        var ready = false;
        var dialog = new ContentDialog(window.DialogHostControl)
        {
            Title = "开启调试模式",
            Content = "开启后不检查游戏有没有启动，也不要求注入成功。本次关闭程序后会自动关掉。要开启吗？",
            PrimaryButtonText = "开启",
            CloseButtonText = "取消",
            PrimaryButtonAppearance = ControlAppearance.Secondary,
            DialogWidth = 420,
        };
        dialog.Opacity = 0;
        dialog.Opened += (_, _) =>
        {
            dialog.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.HoldEnd,
            });
            dialog.Dispatcher.BeginInvoke(() => ArmConfirm(dialog, () => ready = true), DispatcherPriority.Loaded);
        };
        var finishing = false;
        dialog.Closing += (_, args) =>
        {
            if (finishing) return;
            if (args.Result == ContentDialogResult.Primary && !ready)
            {
                args.Cancel = true;
                return;
            }

            args.Cancel = true;
            finishing = true;
            var result = args.Result;
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(140))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn },
                FillBehavior = FillBehavior.HoldEnd,
            };
            fade.Completed += (_, _) => dialog.Dispatcher.BeginInvoke(() => dialog.Hide(result));
            dialog.BeginAnimation(UIElement.OpacityProperty, fade);
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private static void ArmConfirm(ContentDialog dialog, Action ready)
    {
        var button = FindButton(dialog, "开启");
        if (button is null)
        {
            _ = Task.Delay(TimeSpan.FromSeconds(5)).ContinueWith(_ =>
                dialog.Dispatcher.BeginInvoke(() =>
                {
                    ready();
                    dialog.PrimaryButtonAppearance = ControlAppearance.Primary;
                }));
            return;
        }

        button.IsHitTestVisible = false;
        var layer = AdornerLayer.GetAdornerLayer(button);
        if (layer is null)
        {
            _ = Task.Delay(TimeSpan.FromSeconds(5)).ContinueWith(_ =>
                dialog.Dispatcher.BeginInvoke(() =>
                {
                    ready();
                    dialog.PrimaryButtonAppearance = ControlAppearance.Primary;
                    button.IsHitTestVisible = true;
                }));
            return;
        }

        var adorner = new ConfirmAdorner(button);
        layer.Add(adorner);
        var animation = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(5)) { FillBehavior = FillBehavior.HoldEnd };
        animation.Completed += (_, _) =>
        {
            ready();
            dialog.PrimaryButtonAppearance = ControlAppearance.Primary;
            button.IsHitTestVisible = true;
            layer.Remove(adorner);
        };
        adorner.BeginAnimation(ConfirmAdorner.ProgressProperty, animation);
    }

    private static Wpf.Ui.Controls.Button? FindButton(DependencyObject root, string label)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Wpf.Ui.Controls.Button button && button.Content?.ToString() == label)
                return button;
            var nested = FindButton(child, label);
            if (nested is not null) return nested;
        }
        return null;
    }

    private sealed class ConfirmAdorner : Adorner
    {
        public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
            nameof(Progress), typeof(double), typeof(ConfirmAdorner),
            new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly SolidColorBrush Fill = CreateFill();

        public ConfirmAdorner(UIElement adorned) : base(adorned) => IsHitTestVisible = false;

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
