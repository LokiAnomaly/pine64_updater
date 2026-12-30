using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using PinecilUpdater.Core;

namespace PinecilUpdater;

public sealed class MainWindow : Window
{
    private enum Severity { Success, Caution, Critical }

    private string _tool = "";

    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly TextBlock _deviceStatus = Text("Looking for Pinecil…");
    private readonly TextBlock _sourceStatus = Text("");
    private readonly TextBlock _flashStatus = Text("Keep USB connected until it finishes.");
    private readonly TextBlock _fileName = Text("");
    private readonly TextBlock _filePath = Text("");
    private readonly ComboBox _images = new() { Name = "Images" };
    private readonly Button _flashButton = new() { Content = "Update…", MinWidth = 120, IsEnabled = false };
    private readonly Button _reloadButton = new() { Content = "Reload from GitHub" };
    private readonly Button _browseButton = new() { Content = "Use a file…" };
    private readonly Button _driverButton = new() { Content = "Get Zadig (install WinUSB)", IsVisible = false };
    private readonly Button _useReleaseButton = new() { Content = "Back to IronOS release", IsVisible = false };
    private Border _firmwareCard = null!;
    private readonly TextBlock _languageLabel = new() { Text = "Choose a language", Margin = new Thickness(0, 12, 0, 4) };
    private List<FirmwareImage> _release = [];
    private readonly Border _fileBanner = new Border { IsVisible = false, Padding = new Thickness(12), CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(2), Margin = new Thickness(0, 8, 0, 0) }.Brush(Border.BorderBrushProperty, "AppAccent");
    private readonly Border _infoBar = new Border { IsVisible = false, CornerRadius = new CornerRadius(4), Padding = new Thickness(16, 12), Margin = new Thickness(0, 8, 0, 0), BorderThickness = new Thickness(1) }.Brush(Border.BorderBrushProperty, "CardStroke");
    private readonly TextBlock _infoTitle = Text("");
    private readonly TextBlock _infoMessage = Text("");
    private readonly TextBlock _infoIcon = Text("");
    private readonly TextBox _log = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        Height = 160,
        FontSize = 12,
        FontFamily = new FontFamily("Cascadia Mono, Consolas"),
        PlaceholderText = "Output from dfu-util appears here during an update.",
    };
    private readonly Expander _details = new() { Header = "Details", IsExpanded = false, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly ProgressBar _flashProgress = new() { Height = 4, Margin = new Thickness(0, 12, 0, 0), IsVisible = false };
    private readonly Grid _shell = new();
    private readonly Grid _dialog = new() { IsVisible = false };
    private readonly StackPanel _updatePage = new();
    private readonly StackPanel _aboutPage = new() { IsVisible = false };
    private readonly ListBox _nav = new() { Margin = new Thickness(4, 8), BorderThickness = new Thickness(0), Background = Brushes.Transparent };
    private readonly TextBlock _dialogText = Text("");
    private readonly Button _cancelButton = new() { Content = "Cancel" };

    private DeviceState _device = DeviceState.NotFound;
    private Task _scan = Task.CompletedTask;
    private FirmwareImage? _pending;
    private bool _flashing;
    private bool _loading;

    public MainWindow()
    {
        Title = "Pinecil Updater";
        Width = 960;
        Height = 760;
        MinWidth = 720;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 14;

        LoadIcon();
        BuildUI();
        Content = BuildRoot();

        _nav.SelectedIndex = 0;
        _poll.Tick += (_, _) => { if (_scan.IsCompleted) _scan = ScanAsync(); };
        TransparencyLevelHint = [WindowTransparencyLevel.Mica, WindowTransparencyLevel.None];
        ActualThemeVariantChanged += (_, _) => ApplyBackdrop();
        PropertyChanged += (_, e) =>
        {
            if (e.Property == ActualTransparencyLevelProperty || e.Property == IsActiveProperty) ApplyBackdrop();
        };

        Opened += async (_, _) =>
        {
            ApplyBackdrop();
            try
            {
                _tool = BundledTool.Extract();
                _poll.Start();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _deviceStatus.Text = "Could not unpack dfu-util.";
                ShowInfo(Severity.Critical, "Could not unpack dfu-util", e.Message);
            }
            await LoadReleaseAsync();
        };
        Closing += OnClosing;
    }

    // Mica only shows through a transparent window. Like other Windows 11 apps, an inactive
    // window turns solid, as does any window where Mica is not available.
    private void ApplyBackdrop() =>
        Background = IsActive && ActualTransparencyLevel == WindowTransparencyLevel.Mica
            ? Brushes.Transparent
            : Ui.BrushFor("WindowFallback");

    private void LoadIcon()
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://PinecilUpdater/app.ico"));
            Icon = new WindowIcon(stream);
        }
        catch
        {
        }
    }

    private Control BuildRoot()
    {
        var root = new Grid();
        root.Children.Add(_shell);
        BuildDialog();
        root.Children.Add(_dialog);
        return root;
    }

    private void BuildDialog()
    {
        _dialog.Background = new SolidColorBrush(Color.FromArgb(128, 0, 0, 0));
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(Heading("Update this Pinecil?", 20));
        _dialogText.TextWrapping = TextWrapping.Wrap;
        _dialogText.Margin = new Thickness(0, 12);
        panel.Children.Add(_dialogText);
        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Margin = new Thickness(0, 12, 0, 0) };
        var update = new Button { Content = "Update", Margin = new Thickness(0, 0, 4, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
        update.HorizontalContentAlignment = HorizontalAlignment.Center;
        Grid.SetColumn(update, 0);
        update.Accent().Click += OnFlash;
        _cancelButton.Margin = new Thickness(4, 0, 0, 0);
        _cancelButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        _cancelButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        _cancelButton.Click += OnCancelDialog;
        Grid.SetColumn(_cancelButton, 1);
        buttons.Children.Add(update);
        buttons.Children.Add(_cancelButton);
        panel.Children.Add(buttons);

        var box = Ui.Card(panel, new Thickness(24));
        box.MaxWidth = 480;
        box.VerticalAlignment = VerticalAlignment.Center;
        box.HorizontalAlignment = HorizontalAlignment.Center;
        box.Brush(Border.BackgroundProperty, "WindowFallback");
        _dialog.Children.Add(box);
    }

    private void BuildUI()
    {
        _shell.ColumnDefinitions = new ColumnDefinitions("200,*");

        _nav.SelectionChanged += OnNavigate;
        _nav.Items.Add(NavItem("Update", "\uE945"));
        _nav.Items.Add(NavItem("About", "\uE946"));
        _shell.Children.Add(_nav);

        var right = new DockPanel { Margin = new Thickness(24, 16) };
        Grid.SetColumn(right, 1);

        BuildInfoBar();
        DockPanel.SetDock(_infoBar, Dock.Bottom);
        right.Children.Add(_infoBar);

        var scroller = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        var content = new Grid { MaxWidth = 736, Margin = new Thickness(0, 0, 16, 0) }; // clear of the scrollbar
        content.Children.Add(BuildUpdatePage());
        content.Children.Add(BuildAboutPage());
        scroller.Content = content;
        right.Children.Add(scroller);
        _shell.Children.Add(right);
    }

    private ListBoxItem NavItem(string name, string glyph)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(new TextBlock { Text = glyph, FontFamily = Ui.Icons, FontSize = 16, Width = 28, VerticalAlignment = VerticalAlignment.Center });
        panel.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
        var item = new ListBoxItem { Content = panel, Height = 36, Margin = new Thickness(0, 2), Padding = new Thickness(8, 0) };
        return item;
    }

    private StackPanel BuildUpdatePage()
    {
        _updatePage.Children.Add(Heading("Update Pinecil V1", 28));

        var connect = new StackPanel();
        connect.Children.Add(Strong("1. Connect in update mode"));
        connect.Children.Add(Caption("Unplug the DC barrel jack. Hold the (-) button, connect USB-C to the PC, wait about 10 seconds, then release. The screen stays black.", 4, 8));
        try
        {
            var image = new Image { MaxHeight = 140, HorizontalAlignment = HorizontalAlignment.Center };
            using var stream = AssetLoader.Open(new Uri("avares://PinecilUpdater/pinecil_flashing.png"));
            image.Source = new Bitmap(stream);
            connect.Children.Add(image);
        }
        catch
        {
        }
        connect.Children.Add(_deviceStatus);
        _deviceStatus.Margin = new Thickness(0, 8, 0, 0);
        _deviceStatus.FontWeight = FontWeight.SemiBold;
        _deviceStatus.Brush(TextBlock.ForegroundProperty, "AppAccent");
        _driverButton.Click += OnOpenZadig;
        _driverButton.Margin = new Thickness(0, 8, 0, 0);
        connect.Children.Add(_driverButton);
        _updatePage.Children.Add(Ui.Card(connect, new Thickness(16)));

        var firmware = new StackPanel();
        firmware.Children.Add(Strong("2. Choose firmware"));
        _sourceStatus.FontSize = 12;
        _sourceStatus.TextWrapping = TextWrapping.Wrap;
        _sourceStatus.Margin = new Thickness(0, 4, 0, 8);
        firmware.Children.Add(_sourceStatus);
        var fileDock = new DockPanel();
        fileDock.Children.Add(new TextBlock { Text = "\uE8A5", FontFamily = Ui.Icons, FontSize = 24, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center });
        _useReleaseButton.Click += OnUseRelease;
        DockPanel.SetDock(_useReleaseButton, Dock.Right);
        fileDock.Children.Add(_useReleaseButton);
        var fileText = new StackPanel();
        _fileName.FontWeight = FontWeight.SemiBold;
        fileText.Children.Add(Strong("Using your own file, not the IronOS download"));
        fileText.Children.Add(_fileName);
        _filePath.FontSize = 12;
        fileText.Children.Add(_filePath);
        fileDock.Children.Add(fileText);
        _fileBanner.Child = fileDock;

        var buttons = new WrapPanel();
        _reloadButton.Margin = new Thickness(0, 0, 8, 0);
        _browseButton.Click += OnBrowse;
        _reloadButton.Click += OnReload;
        buttons.Children.Add(_reloadButton);
        buttons.Children.Add(_browseButton);
        firmware.Children.Add(buttons);
        firmware.Children.Add(_fileBanner);

        firmware.Children.Add(_languageLabel);
        _images.SelectionChanged += OnImageSelected;
        firmware.Children.Add(_images);
        _firmwareCard = Ui.Card(firmware, new Thickness(16));
        _updatePage.Children.Add(_firmwareCard);

        var flash = new DockPanel();
        var flashText = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        flashText.Children.Add(Strong("3. Write to Pinecil"));
        _flashStatus.FontSize = 12;
        flashText.Children.Add(_flashStatus);
        DockPanel.SetDock(_flashButton, Dock.Right);
        _flashButton.VerticalAlignment = VerticalAlignment.Center;
        _flashButton.Accent().Click += OnAskFlash;
        flash.Children.Add(_flashButton);
        flash.Children.Add(flashText);
        var flashStack = new StackPanel();
        flashStack.Children.Add(flash);
        flashStack.Children.Add(_flashProgress);
        _updatePage.Children.Add(Ui.Card(flashStack, new Thickness(16)));

        _details.Content = _log;
        _updatePage.Children.Add(_details);
        return _updatePage;
    }

    private StackPanel BuildAboutPage()
    {
        _aboutPage.Children.Add(Heading("About", 28));

        var version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3);
        var app = new DockPanel();
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://PinecilUpdater/app.ico"));
            var logo = new Image { Source = new Bitmap(stream), Width = 48, Height = 48, Margin = new Thickness(0, 0, 16, 0) };
            DockPanel.SetDock(logo, Dock.Left);
            app.Children.Add(logo);
        }
        catch
        {
        }
        var name = AboutText($"Pinecil Updater {version}", "Firmware updater for the original Pinecil V1. A community fork, not an official PINE64 app.");
        name.VerticalAlignment = VerticalAlignment.Center;
        app.Children.Add(name);
        _aboutPage.Children.Add(Ui.Card(app, new Thickness(16)));

        AddAboutCard("Made by Loki \u2206\u2207\u2206 (LokiAnomaly)",
            "Copyright © 2026 LokiAnomaly. Open source under GPL-3.0, without any warranty.");

        AddAboutCard("Based on PINE64 Updater by Marek Kraus and the PINE64 community",
            "MIT License. Copyright © 2022.",
            LinkButton("https://github.com/pine64/pine64_updater"));

        var project = LinkButton("https://github.com/LokiAnomaly/pine64_updater").Accent();
        AddAboutCard("Project", "Source code, releases and issue tracker", project);

        AddAboutCard("Bundled and downloaded software",
            "dfu-util (GPL-2.0) writes the firmware using libusb (LGPL-2.1). The firmware is IronOS by Ralim.",
            LinkButton("https://dfu-util.sourceforge.net/releases/"),
            LinkButton("https://libusb.info/"),
            LinkButton("https://github.com/Ralim/IronOS"));

        _aboutPage.Children.Add(LicenseBox.Build());
        return _aboutPage;
    }

    private static StackPanel AboutText(string title, string detail)
    {
        var panel = new StackPanel();
        panel.Children.Add(Strong(title));
        panel.Children.Add(Caption(detail, 4, 0));
        return panel;
    }

    private void AddAboutCard(string title, string detail, params Button[] links)
    {
        var panel = AboutText(title, detail);
        if (links.Length > 0)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            foreach (var link in links) row.Children.Add(link);
            panel.Children.Add(row);
        }
        _aboutPage.Children.Add(Ui.Card(panel, new Thickness(16)));
    }

    private Button LinkButton(string url)
    {
        var button = new Button
        {
            Content = url.Replace("https://", "").TrimEnd('/'),
            Margin = new Thickness(0, 8, 8, 0),
        };
        button.Click += async (_, _) => await OpenLinkAsync(url);
        return button;
    }

    private async Task OpenLinkAsync(string url)
    {
        try
        {
            var launcher = TopLevel.GetTopLevel(this)?.Launcher;
            if (launcher == null || !await launcher.LaunchUriAsync(new Uri(url)))
                ShowInfo(Severity.Critical, "Could not open the link", $"Visit {url}");
        }
        catch
        {
            ShowInfo(Severity.Critical, "Could not open the link", $"Visit {url}");
        }
    }

    private void BuildInfoBar()
    {
        var dock = new DockPanel();
        var dismiss = new Button { Content = "\uE711", FontFamily = Ui.Icons, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        dismiss.Click += OnDismissInfo;
        DockPanel.SetDock(dismiss, Dock.Right);
        dock.Children.Add(dismiss);
        _infoIcon.FontFamily = Ui.Icons;
        _infoIcon.Margin = new Thickness(0, 2, 12, 0);
        DockPanel.SetDock(_infoIcon, Dock.Left);
        dock.Children.Add(_infoIcon);
        var text = new StackPanel();
        _infoTitle.FontWeight = FontWeight.SemiBold;
        text.Children.Add(_infoTitle);
        _infoMessage.TextWrapping = TextWrapping.Wrap;
        text.Children.Add(_infoMessage);
        dock.Children.Add(text);
        _infoBar.Child = dock;
    }

    private static TextBlock Heading(string text, double size) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = FontWeight.SemiBold,
        Margin = new Thickness(0, 0, 0, 16),
        TextWrapping = TextWrapping.Wrap,
    };

    private static TextBlock Strong(string text) => new()
    {
        Text = text,
        FontSize = 14,
        FontWeight = FontWeight.SemiBold,
        TextWrapping = TextWrapping.Wrap,
    };

    private static TextBlock Caption(string text, double top, double bottom) => new()
    {
        Text = text,
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, top, 0, bottom),
    };

    private static TextBlock Text(string text) => new() { Text = text };

    private async Task ScanAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            var result = await DfuUtil.RunAsync(_tool, DfuUtil.ListArguments, null, limit.Token);
            _device = DfuUtil.ParseList(result.Output);
        }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException or OperationCanceledException)
        {
            _device = DeviceState.NotFound;
        }
        var text = _device switch
        {
            DeviceState.Ready => "✓ Pinecil is ready.",
            DeviceState.NeedsDriver => "Pinecil found, but it needs the WinUSB driver. Run Zadig once.",
            DeviceState.Several => "More than one Pinecil-type device found. Leave only one connected.",
            _ => "Waiting for Pinecil…",
        };
        if (_deviceStatus.Text != text) _deviceStatus.Text = text;
        _driverButton.IsVisible = _device == DeviceState.NeedsDriver;
        UpdateButtons();
    }

    private async void OnOpenZadig(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        await OpenLinkAsync("https://zadig.akeo.ie/");

    private async Task LoadReleaseAsync()
    {
        _loading = true;
        UpdateButtons();
        _sourceStatus.Text = "Downloading the latest IronOS release…";
        try
        {
            var (version, images) = await Firmware.DownloadAsync();
            _release = images;
            var selected = _images.SelectedItem as FirmwareImage;
            // Do not replace the user's own file if they picked one.
            if (selected?.FilePath != null) _useReleaseButton.IsVisible = true;
            else ShowRelease(selected?.Name);
            _sourceStatus.Text = $"IronOS {version} was detected on GitHub.";
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or IOException
            or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException)
        {
            _sourceStatus.Text = "Could not download. You can still use a .dfu file.";
            ShowInfo(Severity.Caution, "Download failed", e.Message);
        }
        _loading = false;
        UpdateButtons();
    }

    private async void OnReload(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        _infoBar.IsVisible = false;
        await LoadReleaseAsync();
    }

    private async void OnBrowse(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var top = TopLevel.GetTopLevel(this);
            if (top == null) return;
            var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                Title = "Choose Pinecil firmware",
                FileTypeFilter =
                [
                    new FilePickerFileType("Pinecil firmware (.zip, .dfu, .bin)") { Patterns = ["*.zip", "*.dfu", "*.bin"] },
                ],
            });
            var file = files.FirstOrDefault();
            if (file?.TryGetLocalPath() is not { } path) return;
            var zip = Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase);
            if (new FileInfo(path).Length > (zip ? 50_000_000 : 1_000_000))
                throw new IOException("The file is too large for a Pinecil V1.");
            var images = Firmware.ReadUserFile(path, File.ReadAllBytes(path));
            _images.ItemsSource = images;
            _images.SelectedItem = DefaultImage(images);
            _infoBar.IsVisible = false;
        }
        catch (InvalidDataException ex)
        {
            ShowInfo(Severity.Critical, "Cannot use this file", ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowInfo(Severity.Critical, "Cannot open the file", ex.Message);
        }
    }

    private static FirmwareImage? DefaultImage(IEnumerable<FirmwareImage> release) =>
        release.FirstOrDefault(i => i.Name == "Pinecil_EN.dfu") ?? release.FirstOrDefault();

    private void OnUseRelease(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => ShowRelease(null);

    private void ShowRelease(string? name)
    {
        _images.ItemsSource = _release;
        _images.SelectedItem = _release.FirstOrDefault(i => i.Name == name) ?? DefaultImage(_release);
    }

    private void OnImageSelected(object? sender, SelectionChangedEventArgs e)
    {
        var image = _images.SelectedItem as FirmwareImage;
        var path = image?.FilePath;
        _fileBanner.IsVisible = path != null;
        _fileName.Text = path != null ? Path.GetFileName(path) : "";
        _filePath.Text = path ?? "";
        _useReleaseButton.IsVisible = _release.Count > 0;
        _flashButton.Content = path != null ? "Update from file…" : "Update…";
        // A single .dfu or .bin has one fixed language; an archive offers several.
        var choosable = path == null || image!.FromArchive;
        _images.IsEnabled = choosable;
        _languageLabel.Opacity = choosable ? 1 : 0.4;
        if (!_flashing)
        {
            _flashProgress.IsVisible = false;
            _flashStatus.Text = "Keep USB connected until it finishes.";
        }
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        _firmwareCard.IsEnabled = !_flashing;
        _reloadButton.IsEnabled = !_loading;
        _flashButton.IsEnabled = !_flashing && !_loading && _device == DeviceState.Ready && _images.SelectedItem != null;
    }

    private void OnAskFlash(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_images.SelectedItem is not FirmwareImage image) return;
        if (DfuSeFile.Validate(image.Data) is { } problem)
        {
            ShowInfo(Severity.Critical, "Cannot use this image", problem);
            return;
        }
        _pending = image;
        _dialogText.Text = image.FilePath is not { } path
            ? $"{image.Name} from the IronOS release will be written to the Pinecil V1."
            : image.FromArchive
                ? $"{image.Name} from your archive will be written to the Pinecil V1:\n{path}"
                : $"Your own file will be written to the Pinecil V1:\n{path}";
        if (image.FilePath?.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) == true)
            _dialogText.Text += "\n\nA .bin file does not say which device it is for. Make sure it is for the Pinecil V1.";
        _shell.IsEnabled = false;
        _dialog.IsVisible = true;
        _cancelButton.Focus();
    }

    private void OnCancelDialog(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        _dialog.IsVisible = false;
        _shell.IsEnabled = true;
    }

    private async void OnFlash(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        OnCancelDialog(sender!, e);
        if (_pending is not { } image || _flashing) return;

        _flashing = true;
        _poll.Stop();
        UpdateButtons();
        _infoBar.IsVisible = false;
        _log.Clear();
        _flashProgress.Value = 0;
        _flashProgress.IsVisible = true;
        _flashStatus.Text = "Starting…";

        var file = Path.Combine(Path.GetTempPath(), $"pinecil-{Guid.NewGuid():N}.dfu");
        try
        {
            await _scan;
            await File.WriteAllBytesAsync(file, image.Data);
            var result = await DfuUtil.RunAsync(_tool, DfuUtil.FlashArguments(file),
                line => Dispatcher.UIThread.Post(() => Report(line)));
            if (result.Code == 0)
            {
                _flashProgress.Value = 100;
                _flashStatus.Text = "Done.";
                ShowInfo(Severity.Success, "Pinecil updated", "Unplug it, then power it normally.");
            }
            else Failed($"dfu-util ended with code {result.Code}. Reconnect in update mode and try again. See Details.");
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            Failed(ex.Message);
        }
        finally
        {
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            _flashing = false;
            _device = DeviceState.NotFound;
            _poll.Start();
            UpdateButtons();
        }
    }

    private void Report(string line)
    {
        if (DfuUtil.ParseProgress(line) is { } progress)
        {
            var writing = progress.Step == "Download";
            _flashProgress.Value = (writing ? 50 : 0) + progress.Percent / 2.0;
            _flashStatus.Text = $"{(writing ? "Writing" : "Erasing")}… {progress.Percent}%";
            return;
        }
        _log.Text += line + Environment.NewLine;
        _log.CaretIndex = _log.Text?.Length ?? 0;
    }

    private void Failed(string message)
    {
        _flashStatus.Text = "Update failed.";
        _flashProgress.IsVisible = false;
        _details.IsExpanded = true;
        Dispatcher.UIThread.Post(() => _details.BringIntoView(), DispatcherPriority.Background);
        ShowInfo(Severity.Critical, "Update failed", message);
    }

    private void OnNavigate(object? sender, SelectionChangedEventArgs e)
    {
        _updatePage.IsVisible = _nav.SelectedIndex == 0;
        _aboutPage.IsVisible = _nav.SelectedIndex == 1;
    }

    private void ShowInfo(Severity severity, string title, string message)
    {
        var (colorKey, glyph) = severity switch
        {
            Severity.Success => ("SystemFillColorSuccess", "\uE73E"),
            Severity.Caution => ("SystemFillColorCaution", "\uE7BA"),
            _ => ("SystemFillColorCritical", "\uEA39"),
        };
        _infoBar.Background = severity switch
        {
            Severity.Success => Ui.BrushFor("SuccessFill"),
            Severity.Caution => Ui.BrushFor("CautionFill"),
            _ => Ui.BrushFor("CriticalFill"),
        };
        _infoIcon.Foreground = Ui.BrushFor(colorKey);
        _infoIcon.Text = glyph;
        _infoTitle.Text = title;
        _infoMessage.Text = message;
        _infoBar.IsVisible = true;
    }

    private void OnDismissInfo(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => _infoBar.IsVisible = false;

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!_flashing) return;
        e.Cancel = true;
        ShowInfo(Severity.Caution, "Update in progress", "Wait until it finishes before closing.");
    }
}
