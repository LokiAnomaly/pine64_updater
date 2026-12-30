using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;

namespace PinecilUpdater;

internal static class Ui
{
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static T Brush<T>(this T control, AvaloniaProperty property, string key) where T : Control
    {
        control.Bind(property, control.GetResourceObservable(key));
        return control;
    }

    public static Border Card(Control child, Thickness padding) => new Border
    {
        Child = child,
        Padding = padding,
        Margin = new Thickness(0, 0, 0, 8),
        CornerRadius = new CornerRadius(8),
        BorderThickness = new Thickness(1),
    }.Brush(Border.BackgroundProperty, "CardFill")
     .Brush(Border.BorderBrushProperty, "CardStroke");

    public static DynamicResourceExtension Resource(string key) => new(key);

    public static IBrush BrushFor(string key)
    {
        if (Application.Current?.TryGetResource(key, Application.Current.ActualThemeVariant, out var value) == true && value is IBrush brush)
            return brush;
        return Brushes.Transparent;
    }
}
