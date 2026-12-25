using System.IO.Compression;
using PinecilUpdater.Core;

var failed = 0;
void Check(bool ok, string name) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}"); if (!ok) failed++; }

// Optional arguments: a good .dfu, then images that must be rejected.
if (args.Length > 0)
{
    Check(DfuSeFile.Validate(File.ReadAllBytes(args[0])) == null, "accepts IronOS-packed image");
    foreach (var bad in args.Skip(1))
        Check(DfuSeFile.Validate(File.ReadAllBytes(bad)) != null, $"rejects {Path.GetFileName(bad)}");
    var damaged = File.ReadAllBytes(args[0]);
    damaged[damaged.Length / 2] ^= 1;
    Check(DfuSeFile.Validate(damaged) != null, "rejects a flipped bit");
    Check(DfuSeFile.Validate(File.ReadAllBytes(args[0])[..100]) != null, "rejects a truncated file");
}
Check(DfuSeFile.Validate([1, 2, 3]) != null, "rejects junk");

Check(DfuUtil.ParseProgress("Erase   \t[=====                    ]  22%        16384 bytes") == ("Erase", 22), "erase progress");
Check(DfuUtil.ParseProgress("Download\t[=========================] 100%        70000 bytes") == ("Download", 100), "download progress");
Check(DfuUtil.ParseProgress("Opening DFU capable USB device...") == null, "other lines");

const string found = "Found DFU: [28e9:0189] ver=1000, devnum=5, cfg=1, intf=0, path=\"1-2\", alt=";
Check(DfuUtil.ParseList("") == DeviceState.NotFound, "no device");
Check(DfuUtil.ParseList(found + "1\n" + found + "0\n") == DeviceState.Ready, "one device, two alt settings");
Check(DfuUtil.ParseList(found + "0\n" + found.Replace("1-2", "1-3") + "0\n") == DeviceState.Several, "two devices");
Check(DfuUtil.ParseList("dfu-util: Cannot open DFU device 28e9:0189 found on devnum 1 (LIBUSB_ERROR_NOT_SUPPORTED)") == DeviceState.NeedsDriver, "missing driver");

var release = Firmware.ParseRelease("""{"tag_name":"v9","assets":[{"name":"Pinecil.zip","browser_download_url":"u","digest":"sha256:ab"},{"name":"Pinecilv2.zip","browser_download_url":"v"}]}""");
Check(release.Assets.Count == 1 && release.Assets[0].Sha256 == "ab", "release picks V1 asset only");

var memory = new MemoryStream();
using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
    foreach (var n in new[] { "Pinecil_EN.dfu", "Pinecil_EN.hex", "Pinecilv2_EN.dfu" }) zip.CreateEntry(n);
Check(Firmware.ReadImages(memory.ToArray()).Select(i => i.Name).SequenceEqual(["Pinecil_EN.dfu"]), "zip offers V1 .dfu only");

// A real child process, to exercise the CR/LF line splitting.
if (!OperatingSystem.IsWindows())
{
    var lines = new List<string>();
    var run = await DfuUtil.RunAsync("/bin/sh", ["-c", "printf 'a\\rb\\nc'; exit 3"], lines.Add);
    Check(run.Code == 3 && lines.SequenceEqual(["a", "b", "c"]), "process output and exit code");
}
return failed;
