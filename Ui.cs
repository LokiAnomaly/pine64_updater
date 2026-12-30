using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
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

    /// <summary>Fills a button with the accent colour, including its hover, pressed and disabled looks.</summary>
    public static Button Accent(this Button button)
    {
        button.Template = new FuncControlTemplate<Button>((owner, _) =>
        {
            var presenter = new ContentPresenter
            {
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            presenter[!ContentPresenter.ContentProperty] = owner[!ContentControl.ContentProperty];
            presenter[!ContentPresenter.PaddingProperty] = owner[!TemplatedControl.PaddingProperty];
            presenter[!ContentPresenter.CornerRadiusProperty] = owner[!TemplatedControl.CornerRadiusProperty];

            IDisposable? background = null, foreground = null;
            void Refresh()
            {
                var enabled = owner.IsEffectivelyEnabled;
                background?.Dispose();
                foreground?.Dispose();
                background = presenter.Bind(ContentPresenter.BackgroundProperty,
                    presenter.GetResourceObservable(enabled ? "AppAccent" : "SubtleSecondary"));
                foreground = presenter.Bind(ContentPresenter.ForegroundProperty,
                    presenter.GetResourceObservable(enabled ? "AppOnAccent" : "TextSecondary"));
                presenter.Opacity = !enabled ? 1 : owner.IsPressed ? 0.8 : owner.IsPointerOver ? 0.9 : 1;
            }
            owner.PropertyChanged += (_, e) =>
            {
                if (e.Property == InputElement.IsEffectivelyEnabledProperty || e.Property == Button.IsPressedProperty
                    || e.Property == InputElement.IsPointerOverProperty) Refresh();
            };
            Refresh();
            return presenter;
        });
        return button;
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
