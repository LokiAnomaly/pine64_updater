using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using PinecilUpdater.Core;

namespace PinecilUpdater;

public partial class MainWindow : Window
{
    private enum Severity { Success, Caution, Critical }

    private static readonly string Tool = Path.Combine(AppContext.BaseDirectory, "dfu-util.exe");

    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(2) };
    private DeviceState _device = DeviceState.NotFound;
    private Task _scan = Task.CompletedTask;
    private FirmwareImage? _pending;
    private bool _flashing;
    private bool _loading;

    public MainWindow()
    {
        InitializeComponent();
        Nav.SelectedIndex = 0;
        _poll.Tick += (_, _) => { if (_scan.IsCompleted) _scan = ScanAsync(); };
        Loaded += async (_, _) =>
        {
            if (File.Exists(Tool)) _poll.Start();
            else
            {
                DeviceStatus.Text = "dfu-util.exe is missing.";
                ShowInfo(Severity.Critical, "dfu-util.exe is missing", $"Put dfu-util.exe and its DLL in {AppContext.BaseDirectory} and restart.");
            }
            await LoadReleaseAsync();
        };
    }

    // ---- device ----

    private async Task ScanAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            var result = await DfuUtil.RunAsync(Tool, DfuUtil.ListArguments, null, limit.Token);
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
        if (DeviceStatus.Text != text) DeviceStatus.Text = text; // avoid repeating it to screen readers
        DriverButton.Visibility = _device == DeviceState.NeedsDriver ? Visibility.Visible : Visibility.Collapsed;
        UpdateButtons();
    }

    private void OnOpenZadig(object sender, RoutedEventArgs e) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://zadig.akeo.ie/") { UseShellExecute = true });

    // ---- firmware ----

    private async Task LoadReleaseAsync()
    {
        _loading = true;
        UpdateButtons();
        SourceStatus.Text = "Downloading the latest IronOS release…";
        try
        {
            var (version, images) = await Firmware.DownloadAsync();
            // A file the user picked stays listed and selected across a reload.
            var selected = Images.SelectedItem as FirmwareImage;
            var files = AllImages().Where(i => i.FilePath != null).ToList();
            Images.ItemsSource = images.Concat(files).ToList();
            Images.SelectedItem = selected?.FilePath != null ? selected
                : images.FirstOrDefault(i => i.Name == selected?.Name) ?? DefaultImage(images);
            SourceStatus.Text = $"IronOS {version}. Choose a language.";
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or IOException
            or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException)
        {
            SourceStatus.Text = "Could not download. You can still use a .dfu file.";
            ShowInfo(Severity.Caution, "Download failed", e.Message);
        }
        _loading = false;
        UpdateButtons();
    }

    private async void OnReload(object sender, RoutedEventArgs e)
    {
        InfoBar.Visibility = Visibility.Collapsed;
        await LoadReleaseAsync();
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Pinecil V1 firmware (*.dfu)|*.dfu" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            if (new FileInfo(dialog.FileName).Length > 1_000_000) throw new IOException("The file is too large for a Pinecil V1.");
            var image = new FirmwareImage(Path.GetFileName(dialog.FileName), File.ReadAllBytes(dialog.FileName), dialog.FileName);
            if (DfuSeFile.Validate(image.Data) is { } problem)
            {
                ShowInfo(Severity.Critical, "Cannot use this file", problem);
                return;
            }
            var list = AllImages().Where(i => i.FilePath != image.FilePath).Append(image).ToList();
            Images.ItemsSource = list;
            Images.SelectedItem = image;
            InfoBar.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowInfo(Severity.Critical, "Cannot open the file", ex.Message);
        }
    }

    private IEnumerable<FirmwareImage> AllImages() => Images.ItemsSource as IEnumerable<FirmwareImage> ?? [];

    private static FirmwareImage? DefaultImage(IEnumerable<FirmwareImage> release) =>
        release.FirstOrDefault(i => i.Name == "Pinecil_EN.dfu") ?? release.FirstOrDefault();

    private void OnUseRelease(object sender, RoutedEventArgs e) =>
        Images.SelectedItem = DefaultImage(AllImages().Where(i => i.FilePath == null));

    private void OnImageSelected(object sender, SelectionChangedEventArgs e)
    {
        var image = Images.SelectedItem as FirmwareImage;
        var path = image?.FilePath;
        FileBanner.Visibility = path != null ? Visibility.Visible : Visibility.Collapsed;
        FileName.Text = path != null ? image!.Name : "";
        FilePathText.Text = path ?? "";
        UseReleaseButton.Visibility = AllImages().Any(i => i.FilePath == null) ? Visibility.Visible : Visibility.Collapsed;
        FlashButton.Content = path != null ? "Update from file…" : "Update…";
        // A "Done" from the previous image would be misleading now.
        if (!_flashing)
        {
            FlashProgress.Visibility = Visibility.Collapsed;
            FlashStatus.Text = "Keep USB connected until it finishes.";
        }
        UpdateButtons();
    }

    // ---- update ----

    private void UpdateButtons()
    {
        FirmwareCard.IsEnabled = !_flashing;
        ReloadButton.IsEnabled = !_loading;
        FlashButton.IsEnabled = !_flashing && !_loading && _device == DeviceState.Ready && Images.SelectedItem != null;
    }

    private void OnAskFlash(object sender, RoutedEventArgs e)
    {
        if (Images.SelectedItem is not FirmwareImage image) return;
        if (DfuSeFile.Validate(image.Data) is { } problem)
        {
            ShowInfo(Severity.Critical, "Cannot use this image", problem);
            return;
        }
        _pending = image;
        DialogText.Text = image.FilePath is { } path
            ? $"Your own file will be written to the Pinecil V1:\n{path}"
            : $"{image.Name} from the IronOS release will be written to the Pinecil V1.";
        Shell.IsEnabled = false;
        Dialog.Visibility = Visibility.Visible;
        CancelButton.Focus();
    }

    private void OnCancelDialog(object sender, RoutedEventArgs e)
    {
        Dialog.Visibility = Visibility.Collapsed;
        Shell.IsEnabled = true;
    }

    private async void OnFlash(object sender, RoutedEventArgs e)
    {
        OnCancelDialog(sender, e);
        if (_pending is not { } image || _flashing) return;

        _flashing = true;
        _poll.Stop();
        UpdateButtons();
        InfoBar.Visibility = Visibility.Collapsed;
        Log.Clear();
        FlashProgress.Value = 0;
        FlashProgress.Visibility = Visibility.Visible;
        FlashStatus.Text = "Starting…";

        var file = Path.Combine(Path.GetTempPath(), $"pinecil-{Guid.NewGuid():N}.dfu");
        try
        {
            await _scan; // never run two dfu-util processes against the device
            await File.WriteAllBytesAsync(file, image.Data);
            // No time limit: killing dfu-util halfway would leave a partial image.
            var result = await DfuUtil.RunAsync(Tool, DfuUtil.FlashArguments(file),
                line => Dispatcher.BeginInvoke(() => Report(line)));
            if (result.Code == 0)
            {
                FlashProgress.Value = 100;
                FlashStatus.Text = "Done.";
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
            FlashProgress.Value = (writing ? 50 : 0) + progress.Percent / 2.0;
            FlashStatus.Text = $"{(writing ? "Writing" : "Erasing")}… {progress.Percent}%";
            return;
        }
        Log.AppendText(line + Environment.NewLine);
        Log.ScrollToEnd();
    }

    private void Failed(string message)
    {
        FlashStatus.Text = "Update failed.";
        FlashProgress.Visibility = Visibility.Collapsed;
        Details.IsExpanded = true;
        ShowInfo(Severity.Critical, "Update failed", message);
    }

    // ---- shell ----

    private void OnNavigate(object sender, SelectionChangedEventArgs e)
    {
        if (AboutPage == null) return;
        UpdatePage.Visibility = Nav.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        AboutPage.Visibility = Nav.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowInfo(Severity severity, string title, string message)
    {
        var (kind, glyph) = severity switch
        {
            Severity.Success => ("Success", "\uE73E"),
            Severity.Caution => ("Caution", "\uE7BA"),
            _ => ("Critical", "\uEA39"),
        };
        InfoBar.SetResourceReference(Border.BackgroundProperty, $"SystemFillColor{kind}BackgroundBrush");
        InfoIcon.SetResourceReference(TextBlock.ForegroundProperty, $"SystemFillColor{kind}Brush");
        InfoIcon.Text = glyph;
        InfoTitle.Text = title;
        InfoMessage.Text = message;
        InfoBar.Visibility = Visibility.Visible;
    }

    private void OnDismissInfo(object sender, RoutedEventArgs e) => InfoBar.Visibility = Visibility.Collapsed;

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_flashing) return;
        e.Cancel = true;
        ShowInfo(Severity.Caution, "Update in progress", "Wait until it finishes before closing.");
    }
}
