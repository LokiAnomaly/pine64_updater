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
            "#F3F3F3", "#B3FFFFFF", "#19000000", "#9E000000", "#0A000000", "#06000000",
            "#DFF6DD", "#FFF4CE", "#FDE7E9", "#0F7B0F", "#9D5D00", "#C42B1C");
        Resources.ThemeDictionaries[ThemeVariant.Dark] = Palette(
            "#202020", "#0DFFFFFF", "#19000000", "#C8FFFFFF", "#0FFFFFFF", "#0AFFFFFF",
            "#393D1B", "#433519", "#442726", "#6CCB5F", "#FCE100", "#FF99A4");

        Resources["AccentFillColorDefault"] = new SolidColorBrush(Color.Parse("#0078D4"));
    }

    private static ResourceDictionary Palette(
        string window, string card, string stroke, string secondary, string hover, string pressed,
        string success, string caution, string critical,
        string successIcon, string cautionIcon, string criticalIcon)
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
            ["SuccessFill"] = Brush(success),
            ["CautionFill"] = Brush(caution),
            ["CriticalFill"] = Brush(critical),
            ["SystemFillColorSuccess"] = Brush(successIcon),
            ["SystemFillColorCaution"] = Brush(cautionIcon),
            ["SystemFillColorCritical"] = Brush(criticalIcon),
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
