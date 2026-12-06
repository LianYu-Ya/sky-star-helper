using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using SkyBadge.Models;
using Wpf.Ui.Controls;
using Image = System.Windows.Controls.Image;

namespace SkyBadge.Controls;

public class DragGhost : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x20;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExToolWindow = 0x80;

    public DragGhost(BadgeEntry entry)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        Width = 40;
        Height = 40;
        Content = Build(entry);
        SourceInitialized += (_, _) => MakeClickThrough();
    }

    public void Follow()
    {
        GetCursorPos(out var point);
        Left = point.X - Width / 2;
        Top = point.Y - Height / 2;
    }

    private static UIElement Build(BadgeEntry entry)
    {
        var grid = new Grid();
        if (entry.HasIcon && entry.Icon is not null)
        {
            grid.Children.Add(new Image
            {
                Source = entry.Icon,
                Margin = new Thickness(4),
                Stretch = Stretch.Uniform,
            });
        }
        else
        {
            var star = new SymbolIcon
            {
                Symbol = SymbolRegular.Star24,
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            star.SetResourceReference(Control.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
            grid.Children.Add(star);
        }

        return new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(8),
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xD0, 0xD0, 0xD0)),
            BorderThickness = new Thickness(1),
            Child = grid,
        };
    }

    private void MakeClickThrough()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLong(handle, GwlExStyle);
        SetWindowLong(handle, GwlExStyle, style | WsExTransparent | WsExNoActivate | WsExToolWindow);
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out PointNative point);

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong(IntPtr handle, int index, int value);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointNative
    {
        public int X;
        public int Y;
    }
}
