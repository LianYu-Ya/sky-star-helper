using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SkyBadge.Controls;
using SkyBadge.ViewModels;

namespace SkyBadge;

public class WheelOverlayWindow : Window
{
    public WheelOverlayWindow()
    {
        Title = "快捷使用";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = true;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        var root = new Grid { Background = Brushes.Transparent };
        var wheel = new BadgeWheel
        {
            Live = true,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        root.Children.Add(wheel);
        Content = root;
        wheel.CenterClicked += (_, _) => Close();
        wheel.SlotUsed += async (_, id) =>
        {
            if (!BadgePageViewModel.Shared.CanUseBadges) return;
            var entry = BadgePageViewModel.Shared.Items.FirstOrDefault(item => item.Id == id);
            if (entry is null) return;
            await BadgePageViewModel.Shared.UseBadgeAsync(entry);
        };
        root.MouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource == root) Close();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
        Loaded += (_, _) =>
        {
            Activate();
            Focus();
        };
    }
}
