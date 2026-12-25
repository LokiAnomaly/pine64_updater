using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PinecilUpdater.Core;

public enum DeviceState { NotFound, Ready, NeedsDriver, Several }

/// <summary>Runs the official dfu-util program and reads its output.</summary>
public static partial class DfuUtil
{
    private const string Id = "28e9:0189";

    [GeneratedRegex(@"^(Erase|Download)\s*\[[= ]*\]\s*(\d{1,3})%")]
    private static partial Regex ProgressLine();

    [GeneratedRegex("path=\"([^\"]+)\"")]
    private static partial Regex UsbPath();

    public static (string Step, int Percent)? ParseProgress(string line)
    {
        var match = ProgressLine().Match(line);
        return match.Success ? (match.Groups[1].Value, int.Parse(match.Groups[2].Value)) : null;
    }

    public static DeviceState ParseList(string output)
    {
        var lines = output.Split('\n').Where(l => l.Contains(Id, StringComparison.OrdinalIgnoreCase)).ToList();
        var found = lines.Where(l => l.TrimStart().StartsWith("Found DFU")).ToList();
        // One device is listed once per alternate setting, so count USB paths.
        var devices = found.Select(l => UsbPath().Match(l).Groups[1].Value).Distinct().Count();
        if (devices > 1) return DeviceState.Several;
        if (devices == 1) return DeviceState.Ready;
        return lines.Any(l => l.Contains("Cannot open")) ? DeviceState.NeedsDriver : DeviceState.NotFound;
    }

    public static string[] ListArguments => ["-l"];

    public static string[] FlashArguments(string file) => ["-d", Id, "-a", "0", "-D", file];

    /// <summary>Calls onLine for each line; dfu-util redraws progress with a bare CR.</summary>
    public static async Task<(int Code, string Output)> RunAsync(
        string program, string[] arguments, Action<string>? onLine = null, CancellationToken cancel = default)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        using var process = Process.Start(start) ?? throw new InvalidOperationException("dfu-util did not start.");
        var all = new StringBuilder();

        async Task ReadAsync(StreamReader reader)
        {
            var line = new StringBuilder();
            var buffer = new char[256];
            void Flush()
            {
                if (line.Length == 0) return;
                var text = line.ToString();
                line.Clear();
                lock (all) all.AppendLine(text);
                onLine?.Invoke(text);
            }
            int read;
            while ((read = await reader.ReadAsync(buffer.AsMemory(), cancel)) > 0)
                foreach (var c in buffer.AsSpan(0, read).ToArray())
                    if (c is '\r' or '\n') Flush();
                    else line.Append(c);
            Flush();
        }

        try
        {
            await Task.WhenAll(ReadAsync(process.StandardOutput), ReadAsync(process.StandardError));
            await process.WaitForExitAsync(cancel);
        }
        catch (OperationCanceledException)
        {
            process.Kill(true);
            throw;
        }
        return (process.ExitCode, all.ToString());
    }
}
