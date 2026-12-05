using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using SkyBadge.Models;
using SkyBadge.Pages;
using SkyBadge.Services;

namespace SkyBadge;

public partial class App : Application
{
    static App()
    {
        // 主题样式会给 Button 配上虚线焦点框；把控件的默认值改成没有。
        FrameworkElement.FocusVisualStyleProperty.OverrideMetadata(
            typeof(Control),
            new FrameworkPropertyMetadata(null));
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.LoadedEvent,
            new RoutedEventHandler(ClearTabFocusVisual));
        DispatcherUnhandledException += OnUnhandledException;
        AppServices.Initialize();

        if (e.Args.Contains("--selftest", StringComparer.OrdinalIgnoreCase))
        {
            var code = RunSelfTest();
            Shutdown(code);
            return;
        }

        if (!SingleInstanceGuard.TryAcquire(out var guard))
        {
            Shutdown();
            return;
        }

        _singleInstance = guard;
        if (_singleInstance is not null)
            _singleInstance.Activated += () => Dispatcher.BeginInvoke(ActivateExistingWindow);

        var window = new MainWindow();
        MainWindow = window;
        var pageArg = e.Args.FirstOrDefault(a => a.StartsWith("--page=", StringComparison.OrdinalIgnoreCase));
        if (pageArg is not null) window.PendingPage = pageArg["--page=".Length..];
        window.Show();
    }

    private static SingleInstanceGuard? _singleInstance;

    private void ActivateExistingWindow()
    {
        if (MainWindow is not MainWindow window) return;
        if (!window.IsVisible) window.ShowFromTray();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
        window.Topmost = true;
        window.Topmost = false;
        window.Focus();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private static void ClearTabFocusVisual(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
            element.FocusVisualStyle = null;
    }

    private static int RunSelfTest()
    {
        var lines = new List<string>
        {
            "光遇徽章助手 2.0（WPF）自检",
            "frozen=" + (Environment.ProcessPath?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true),
            "app_dir=" + AppPaths.AppDir,
            "python_runtime=not used",
            "dotnet=" + Environment.Version,
            "config=" + File.Exists(AppPaths.ConfigPath),
        };

        try
        {
            var started = DateTime.UtcNow;
            var (book, path) = AppServices.Links.Load();
            lines.Add($"badges={book.Count} path={path}");
            lines.Add("links_load_ms=" + (DateTime.UtcNow - started).TotalMilliseconds.ToString("0.0"));

            var parsed = LinksService.ParseText(
                "巫师帽 | https://sky.thatg.co/?s=abc&c=1a&u=9f\n" +
                "绊爱\nhttps://sky.thatg.co/?s=def&c=2b&u=1122\n");
            lines.Add("parse_count=" + parsed.Count);

            var roundtripPath = Path.Combine(Path.GetTempPath(), "skybadge_selftest.txt");
            AppServices.Links.Save(
                [new BadgeEntry("测试", "https://sky.thatg.co/?s=roundtrip&u=abcd")],
                roundtripPath);
            var (roundtrip, _) = AppServices.Links.Load(roundtripPath);
            lines.Add("roundtrip=" + (roundtrip.Count == 1));
            File.Delete(roundtripPath);

            var explorerPid = AppServices.Injector.FindPidByName("explorer.exe");
            lines.Add("process_find=" + (explorerPid > 0));

            var pageTypes = new[]
            {
                typeof(BadgePage), typeof(StatusPage), typeof(LogPage), typeof(SettingsPage),
            };
            started = DateTime.UtcNow;
            foreach (var type in pageTypes)
            {
                var page = (FrameworkElement)Activator.CreateInstance(type)!;
                page.Measure(new Size(1000, 760));
                lines.Add("page_ok=" + type.Name);
            }
            lines.Add("ui_build_ms=" + (DateTime.UtcNow - started).TotalMilliseconds.ToString("0.0"));
            lines.Add("RESULT OK");
        }
        catch (Exception ex)
        {
            lines.Add(ex.ToString());
            lines.Add("RESULT FAIL");
        }

        try
        {
            File.WriteAllText(Path.Combine(AppPaths.AppDir, "selftest.txt"),
                string.Join(Environment.NewLine, lines));
        }
        catch
        {
        }

        return lines.Contains("RESULT OK") ? 0 : 1;
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            File.WriteAllText(Path.Combine(AppPaths.AppDir, "启动错误.txt"), e.Exception.ToString());
        }
        catch
        {
        }
        MessageBox.Show("程序遇到错误，详情已写入同目录的「启动错误.txt」。\n\n"
                        + e.Exception.Message, "光遇徽章助手",
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
