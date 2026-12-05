using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SkyBadge.Controls;

/// <summary>
/// 统一处理页面级滚轮：即使鼠标停在内部 ListBox/Card 上，也滚动整个页面。
/// </summary>
public class SmoothScrollPage : Page
{
    public SmoothScrollPage()
    {
        PreviewMouseWheel += OnPreviewMouseWheel;
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta == 0) return;
        var scroll = FindScrollViewer(this);
        if (scroll is null || scroll.ScrollableHeight <= 0) return;
        scroll.ScrollByWheel(e.Delta);
        e.Handled = true;
    }

    private static SmoothScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is SmoothScrollViewer match) return match;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var found = FindScrollViewer(VisualTreeHelper.GetChild(root, i));
            if (found is not null) return found;
        }
        return null;
    }
}
