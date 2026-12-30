using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace PinecilUpdater;

/// <summary>The licence texts, folded away until asked for.</summary>
internal static class LicenseBox
{
    private sealed record Entry(string Title, string Resource)
    {
        public override string ToString() => Title;
    }

    private static readonly Entry[] Entries =
    [
        new("Pinecil Updater (GPL-3.0)", "app"),
        new("PINE64 Updater (MIT)", "pine64"),
        new("dfu-util (GPL-2.0)", "dfu-util-GPL-2.0"),
        new("libusb (LGPL-2.1)", "libusb-LGPL-2.1"),
        new("Avalonia (MIT)", "Avalonia-MIT"),
        new("SkiaSharp (MIT)", "SkiaSharp-MIT"),
        new("Skia (BSD-3-Clause)", "Skia-BSD-3"),
        new("HarfBuzz (Old MIT)", "HarfBuzz"),
        new("ANGLE (BSD-3-Clause)", "ANGLE-BSD-3"),
        new(".NET runtime (MIT)", "dotnet-MIT"),
    ];

    public static Control Build()
    {
        var text = new SelectableTextBlock
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 16, 0),
        };
        var scroller = new ScrollViewer
        {
            Content = text,
            Height = 320,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        var picker = new ComboBox { ItemsSource = Entries, MinWidth = 260, Margin = new Thickness(0, 0, 0, 12) };
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedItem is not Entry entry) return;
            text.Text = Read(entry.Resource);
            scroller.Offset = default;
        };
        picker.SelectedIndex = 0;

        var panel = new StackPanel();
        panel.Children.Add(picker);
        panel.Children.Add(scroller);
        return new Expander
        {
            Header = "Read the licences",
            Content = panel,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
    }

    private static string Read(string name)
    {
        using var stream = typeof(LicenseBox).Assembly.GetManifestResourceStream("licenses/" + name);
        if (stream == null) return "Licence text is missing from this build.";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
