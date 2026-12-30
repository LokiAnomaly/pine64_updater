using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent2;

namespace PinecilUpdater;

public sealed class App : Application
{
    public override void Initialize()
    {
        Name = "Pinecil Updater";
        Styles.Add(new Fluent2Theme());

        Resources.ThemeDictionaries[ThemeVariant.Light] = Palette(
            "#F3F3F3", "#B3FFFFFF", "#19000000", "#9E000000", "#0A000000", "#06000000");
        Resources.ThemeDictionaries[ThemeVariant.Dark] = Palette(
            "#202020", "#0DFFFFFF", "#19000000", "#C8FFFFFF", "#0FFFFFFF", "#0AFFFFFF");

        Resources["AccentFillColorDefault"] = new SolidColorBrush(Color.Parse("#0078D4"));
        Resources["SuccessFill"] = new SolidColorBrush(Color.Parse("#DFF6DD"));
        Resources["CautionFill"] = new SolidColorBrush(Color.Parse("#FFF4CE"));
        Resources["CriticalFill"] = new SolidColorBrush(Color.Parse("#FDE7E9"));
    }

    private static ResourceDictionary Palette(
        string window, string card, string stroke, string secondary, string hover, string pressed)
    {
        static SolidColorBrush Brush(string color) => new(Color.Parse(color));
        return new ResourceDictionary
        {
            ["WindowFallback"] = Brush(window),
            ["CardFill"] = Brush(card),
            ["CardStroke"] = Brush(stroke),
            ["TextSecondary"] = Brush(secondary),
            ["SubtleSecondary"] = Brush(hover),
            ["SubtleTertiary"] = Brush(pressed),
        };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
