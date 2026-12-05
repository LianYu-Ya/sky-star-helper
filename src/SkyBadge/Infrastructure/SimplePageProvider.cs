using Wpf.Ui.Abstractions;

namespace SkyBadge.Infrastructure;

/// <summary>
/// 复用页面实例，保留徽章列表、日志等状态。
/// </summary>
public sealed class SimplePageProvider : INavigationViewPageProvider
{
    private readonly Dictionary<Type, object> _pages = new();

    public object? GetPage(Type pageType)
    {
        if (_pages.TryGetValue(pageType, out var page)) return page;
        page = Activator.CreateInstance(pageType);
        if (page is not null) _pages[pageType] = page;
        return page;
    }
}
