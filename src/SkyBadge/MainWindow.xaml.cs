using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SkyBadge.Controls;
using SkyBadge.Infrastructure;
using SkyBadge.Models;
using SkyBadge.Pages;
using SkyBadge.Services;
using Wpf.Ui.Controls;

namespace SkyBadge;

public partial class MainWindow
{
    public Wpf.Ui.Controls.ContentDialogHost DialogHostControl => DialogHost;

    private readonly DispatcherTimer _statusTimer;
    private readonly SelectionIndicator _indicator;
    private bool _allowClose;
    private TrayIcon? _tray;

    public MainWindow()
    {
        InitializeComponent();
        RootNavigation.SetPageProviderService(new SimplePageProvider());

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.5) };
        _statusTimer.Tick += async (_, _) =>
        {
            if (!IsVisible || AppServices.Coordinator.IsBusy) return;
            await AppServices.Status.RefreshAsync(true);
        };

        _indicator = new SelectionIndicator(RootNavigation);
        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;
        AppServices.Status.Changed += OnStatusChanged;
        AppServices.Coordinator.BusyChanged += OnBusyChanged;
        RootNavigation.Navigated += OnNavigated;
        RootNavigation.SelectionChanged += (_, _) =>
        {
            if (RootNavigation.SelectedItem is NavigationViewItem item)
                _indicator.MoveTo(item, true);
        };
        RootNavigation.SizeChanged += (_, _) => _indicator.Refresh();
        UpdateStatus(AppServices.Status.Current);
    }

    public string? PendingPage { get; set; }

    public void AllowClose() => _allowClose = true;

    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    public void ExitFromTray()
    {
        _allowClose = true;
        _tray?.Dispose();
        Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        AppServices.Hotkeys.Pressed += OnWheelHotkey;
        AppServices.Hotkeys.Attach(handle);
        if (PresentationSource.FromVisual(this) is HwndSource source)
            source.AddHook((IntPtr _, int message, IntPtr wParam, IntPtr _, ref bool _) =>
            {
                AppServices.Hotkeys.HandleMessage(message, wParam);
                return IntPtr.Zero;
            });
        _tray = TrayIcon.Install(this);
    }

    private void OnWheelHotkey(string id)
    {
        if (id != WheelStore.HotkeyId) return;
        Dispatcher.BeginInvoke(async () =>
        {
            var open = Application.Current.Windows.OfType<WheelOverlayWindow>().FirstOrDefault();
            if (open is not null)
            {
                open.Activate();
                return;
            }

            await AppServices.Status.RefreshAsync(true);
            if (Application.Current.Windows.OfType<WheelOverlayWindow>().Any()) return;
            new WheelOverlayWindow().Show();
        });
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose || !AppServices.Theme.CloseToTray)
        {
            _tray?.Dispose();
            return;
        }

        e.Cancel = true;
        Hide();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!DisclaimerStore.Accepted())
        {
            var accepted = await ShowDisclaimerAsync();
            if (!accepted)
            {
                _allowClose = true;
                Application.Current.Shutdown();
                return;
            }

            DisclaimerStore.MarkAccepted();
        }

        _statusTimer.Start();
        SoftenPaneAnimation();
        _ = AppServices.Status.RefreshAsync();
        if (PendingPage is null)
        {
            NavigateToPage("badges");
            return;
        }
        // 仅用于截图/调试参数 --page=xxx，等 NavigationView 完成初始选择后再跳转。
        await Task.Delay(350);
        NavigateToPage(PendingPage);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _statusTimer.Stop();
        AppServices.Status.Changed -= OnStatusChanged;
        AppServices.Coordinator.BusyChanged -= OnBusyChanged;
    }

    private async Task<bool> ShowDisclaimerAsync()
    {
        var ready = false;
        var body = new StackPanel { MaxWidth = 460 };
        body.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = "使用前请仔细阅读",
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 14),
            TextWrapping = TextWrapping.Wrap,
        });
        body.Children.Add(DisclaimerParagraph(
            "使用本程序前请仔细阅读以下声明。徽章使用功能依靠对游戏进程的内存读写实现，会修改、篡改游戏运行中的数据。"));
        body.Children.Add(DisclaimerParagraph(
            "本程序不构成官方认可的游戏功能。若因此产生账号封禁、限制、数据异常或其他后果，均由使用者自行承担，开发者概不负责。"));
        body.Children.Add(DisclaimerParagraph(
            "是否使用及使用风险请自行判断。继续使用即视为您已知晓并接受上述内容。"));

        var dialog = new ContentDialog(DialogHostControl)
        {
            Title = "光遇徽章助手 · 免责声明",
            Content = body,
            PrimaryButtonText = "已知晓并继续",
            CloseButtonText = "退出程序",
            PrimaryButtonAppearance = ControlAppearance.Secondary,
            DialogWidth = 520,
        };
        dialog.Opacity = 0;
        dialog.Opened += (_, _) =>
        {
            dialog.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.HoldEnd,
            });
            dialog.Dispatcher.BeginInvoke(() => ArmDisclaimer(dialog, () => ready = true), DispatcherPriority.Loaded);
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

    private static System.Windows.Controls.TextBlock DisclaimerParagraph(string text) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        FontSize = 14,
        LineHeight = 22,
        Margin = new Thickness(0, 0, 0, 14),
    };

    private static void ArmDisclaimer(ContentDialog dialog, Action ready)
    {
        var button = FindDialogButton(dialog, "已知晓并继续");
        if (button is null)
        {
            _ = Task.Delay(TimeSpan.FromSeconds(10)).ContinueWith(_ =>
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
            _ = Task.Delay(TimeSpan.FromSeconds(10)).ContinueWith(_ =>
                dialog.Dispatcher.BeginInvoke(() =>
                {
                    ready();
                    dialog.PrimaryButtonAppearance = ControlAppearance.Primary;
                    button.IsHitTestVisible = true;
                }));
            return;
        }

        var adorner = new DisclaimerAdorner(button);
        layer.Add(adorner);
        var animation = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(10)) { FillBehavior = FillBehavior.HoldEnd };
        animation.Completed += (_, _) =>
        {
            ready();
            dialog.PrimaryButtonAppearance = ControlAppearance.Primary;
            button.IsHitTestVisible = true;
            layer.Remove(adorner);
        };
        adorner.BeginAnimation(DisclaimerAdorner.ProgressProperty, animation);
    }

    private static Wpf.Ui.Controls.Button? FindDialogButton(DependencyObject root, string label)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Wpf.Ui.Controls.Button button && button.Content?.ToString() == label)
                return button;
            var nested = FindDialogButton(child, label);
            if (nested is not null) return nested;
        }

        return null;
    }

    private sealed class DisclaimerAdorner : Adorner
    {
        public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
            nameof(Progress), typeof(double), typeof(DisclaimerAdorner),
            new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly SolidColorBrush Fill = CreateFill();

        public DisclaimerAdorner(UIElement adorned) : base(adorned) => IsHitTestVisible = false;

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
            var brush = new SolidColorBrush(Color.FromArgb(128, 120, 170, 230));
            brush.Freeze();
            return brush;
        }
    }

    private static class DisclaimerStore
    {
        public static bool Accepted()
        {
            try
            {
                if (!File.Exists(AppPaths.DisclaimerPath)) return false;
                using var document = JsonDocument.Parse(File.ReadAllText(AppPaths.DisclaimerPath));
                return document.RootElement.TryGetProperty("accepted", out var value)
                       && value.ValueKind == JsonValueKind.True;
            }
            catch
            {
                return false;
            }
        }

        public static void MarkAccepted()
        {
            var path = AppPaths.DisclaimerPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, """{"accepted":true}""");
        }
    }

    public void NavigateToPage(string key)
    {
        var type = key.ToLowerInvariant() switch
        {
            "status" => typeof(StatusPage),
            "log" => typeof(LogPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(BadgePage),
        };
        RootNavigation.Navigate(type);
    }

    private void OnNavigated(NavigationView sender, NavigatedEventArgs args)
    {
        if (args.Page is not FrameworkElement page) return;
        page.BeginAnimation(UIElement.OpacityProperty, null);
        page.Opacity = 1;
        ScrollContentToTop(page);
        Dispatcher.BeginInvoke(() => ScrollContentToTop(page), DispatcherPriority.Loaded);
    }

    private static void ScrollContentToTop(DependencyObject node)
    {
        if (node is SmoothScrollViewer scroll)
            scroll.ScrollToTop();

        var count = VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++)
            ScrollContentToTop(VisualTreeHelper.GetChild(node, i));
    }

    private void SoftenPaneAnimation()
    {
        var pane = FindNamed(RootNavigation, "PaneGrid") ?? FindNamed(RootNavigation, "PaneBorder");
        if (pane is not null)
        {
            pane.BeginAnimation(FrameworkElement.WidthProperty, null);
            pane.ClipToBounds = true;
        }

        SoftenStoryboards(RootNavigation);
    }

    private static void SoftenStoryboards(DependencyObject node)
    {
        if (node is FrameworkElement element)
        {
            foreach (VisualStateGroup group in VisualStateManager.GetVisualStateGroups(element))
            {
                foreach (VisualState state in group.States)
                    SoftenWidthTimeline(state);
            }
        }

        var count = VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++)
            SoftenStoryboards(VisualTreeHelper.GetChild(node, i));
    }

    private static void SoftenWidthTimeline(VisualState state)
    {
        if (state.Storyboard is null) return;
        try
        {
            var board = state.Storyboard.IsFrozen ? state.Storyboard.Clone() : state.Storyboard;
            var duration = TimeSpan.FromMilliseconds(280);
            var changed = false;
            foreach (var timeline in board.Children)
            {
                if (!IsWidthTimeline(timeline)) continue;
                timeline.Duration = duration;
                if (timeline is DoubleAnimation animation)
                {
                    animation.AccelerationRatio = 0;
                    animation.DecelerationRatio = 0;
                    animation.EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut };
                }

                changed = true;
            }

            if (changed)
                state.Storyboard = board;
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static bool IsWidthTimeline(Timeline timeline)
    {
        var path = Storyboard.GetTargetProperty(timeline)?.Path;
        return path is "Width" or "(FrameworkElement.Width)";
    }

    private static FrameworkElement? FindNamed(DependencyObject root, string name)
    {
        if (root is FrameworkElement element && element.Name == name) return element;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var found = FindNamed(VisualTreeHelper.GetChild(root, i), name);
            if (found is not null) return found;
        }

        return null;
    }

    private static T? FindChild<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) return match;
            var nested = FindChild<T>(child);
            if (nested is not null) return nested;
        }

        return null;
    }

    private void OnStatusChanged(object? sender, BadgeStatus status)
    {
        Dispatcher.BeginInvoke(() => UpdateStatus(status));
    }

    private void OnBusyChanged(object? sender, bool busy)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (busy) FooterStatus.Text = "正在注入，请稍候…";
        });
    }

    private void UpdateStatus(BadgeStatus status)
    {
        var text = status.Pid switch
        {
            0 => "未检测到 Sky.exe",
            _ when status.Connected => $"已连接游戏 · PID {status.Pid} · 点徽章即可注入",
            _ when status.ModuleLoaded => $"模块已注入 · 等待 Hook 连接 · PID {status.Pid}",
            _ => $"已发现游戏进程 · PID {status.Pid} · 首次注入会自动加载模块",
        };
        FooterStatus.Text = text;
    }
}
