using System.Windows;

namespace SkyBadge.Controls;

public static class BadgeDrag
{
    public static readonly DependencyProperty SuppressHoverProperty =
        DependencyProperty.RegisterAttached(
            "SuppressHover",
            typeof(bool),
            typeof(BadgeDrag),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static void SetSuppressHover(DependencyObject element, bool value) =>
        element.SetValue(SuppressHoverProperty, value);

    public static bool GetSuppressHover(DependencyObject element) =>
        (bool)element.GetValue(SuppressHoverProperty);
}
