using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace SkyBadge.Services;

public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;

    private TrayIcon(NotifyIcon icon) => _icon = icon;

    public static TrayIcon Install(MainWindow window)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("显示主窗口", null, (_, _) => window.Dispatcher.Invoke(window.ShowFromTray));
        menu.Items.Add("退出", null, (_, _) => window.Dispatcher.Invoke(window.ExitFromTray));
        var icon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Visible = true,
            Text = "光遇徽章助手",
            ContextMenuStrip = menu,
        };
        icon.DoubleClick += (_, _) => window.Dispatcher.Invoke(window.ShowFromTray);
        return new TrayIcon(icon);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }

    private static Icon LoadIcon()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        return File.Exists(path) ? new Icon(path) : SystemIcons.Application;
    }
}
