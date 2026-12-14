using System.Windows;

namespace JellyfinMusic;

// Lets styles in Theme.xaml choose a corner radius for templated controls.
public static class Chrome
{
    public static readonly DependencyProperty RadiusProperty = DependencyProperty.RegisterAttached(
        "Radius",
        typeof(CornerRadius),
        typeof(Chrome),
        new PropertyMetadata(new CornerRadius(8))
    );

    public static CornerRadius GetRadius(DependencyObject element) =>
        (CornerRadius)element.GetValue(RadiusProperty);

    public static void SetRadius(DependencyObject element, CornerRadius value) =>
        element.SetValue(RadiusProperty, value);
}
