using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace SkyBadge.Infrastructure;

/// <summary>
/// 徽章列表按当前排序显示一行数据。自定义显示冷却，没有冷却时改显示添加时间。
/// </summary>
public sealed class ListSortMetaConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        var text = TextOf(values, parameter);
        if (targetType == typeof(Visibility))
            return string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        return text;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();

    private static string TextOf(object[] values, object? parameter)
    {
        if (values.Length < 5 || values.Any(value => value == DependencyProperty.UnsetValue))
            return string.Empty;

        var mode = values[0] is int index ? index : 0;
        var cooldown = values[1] as string ?? string.Empty;
        var hasCooldown = values[2] is true;
        var added = values[3] as string ?? string.Empty;
        var uses = values[4] as string ?? string.Empty;
        var duration = values.Length > 5 ? values[5] as string ?? string.Empty : string.Empty;
        var group = values.Length > 6 ? values[6] as string ?? string.Empty : string.Empty;
        var addedLine = string.IsNullOrEmpty(added) ? "添加时间 未知" : added;
        var sortPart = mode switch
        {
            1 => DateOnly(added),
            2 => addedLine,
            3 => string.IsNullOrEmpty(uses) ? "使用次数 0" : uses,
            _ => hasCooldown && cooldown.Length > 0 ? cooldown : addedLine,
        };
        var timing = new List<string>();
        if (cooldown.Length > 0 && sortPart != cooldown) timing.Add(cooldown);
        if (duration.Length > 0) timing.Add(duration);
        var timingText = string.Join("  ", timing);
        if (string.Equals(parameter as string, "timing", StringComparison.Ordinal))
            return timingText;
        if (!string.Equals(parameter as string, "detail", StringComparison.Ordinal))
            return sortPart;

        var parts = new List<string>();
        if (sortPart.Length > 0) parts.Add(sortPart);
        if (timingText.Length > 0) parts.Add(timingText);
        var line = string.Join("  ", parts);
        if (group.Length == 0) return line;
        return line.Length == 0 ? group : line + " · " + group;
    }

    private static string DateOnly(string added)
    {
        if (string.IsNullOrEmpty(added)) return "添加时间 未知";
        var split = added.LastIndexOf(' ');
        return split > 0 ? added[..split] : added;
    }
}
