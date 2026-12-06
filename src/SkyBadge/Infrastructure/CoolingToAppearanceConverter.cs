using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Wpf.Ui.Controls;

namespace SkyBadge.Infrastructure;

public sealed class RatioToLengthConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var ratio = value is double number ? number : 0d;
        var full = 36d;
        if (parameter is string text && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            full = parsed;
        return Math.Clamp(ratio, 0, 1) * full;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class UseChromeConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        var ready = values.Length > 0 && values[0] is true;
        var cooling = values.Length > 1 && values[1] is true;
        var showFace = ready || cooling;
        if (parameter as string == "visibility")
            return showFace ? Visibility.Visible : Visibility.Collapsed;
        if (parameter as string == "content")
            return showFace ? string.Empty : "使用";
        return showFace && !cooling ? ControlAppearance.Primary : ControlAppearance.Secondary;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class CoolingToAppearanceConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? ControlAppearance.Secondary : ControlAppearance.Primary;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ThemeChoiceAppearanceConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => string.Equals(value as string, parameter as string, StringComparison.OrdinalIgnoreCase)
            ? ControlAppearance.Primary
            : ControlAppearance.Secondary;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
