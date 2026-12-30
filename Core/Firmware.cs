using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace PinecilUpdater.Core;

public sealed record Release(string Version, IReadOnlyList<Asset> Assets);
public sealed record Asset(string Name, string Url, string? Sha256);
/// <param name="FilePath">Set when the user picked the file; null for release images.</param>
public sealed record FirmwareImage(string Name, byte[] Data, string? FilePath = null)
{
    public bool FromArchive => FilePath?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) == true;

    public override string ToString() => FilePath != null && !FromArchive
        ? $"Your file: {Name}"
        : Name.Replace("Pinecil_", "").Replace(".dfu", "").Replace('_', ' ');
}

/// <summary>Gets Pinecil V1 images from the latest IronOS release.</summary>
public static class Firmware
{
    private static readonly string[] Wanted = ["Pinecil.zip", "Pinecil_multi-lang.zip"];

    public static Release ParseRelease(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var assets = root.GetProperty("assets").EnumerateArray()
            .Where(a => Wanted.Contains(a.GetProperty("name").GetString()))
            .Select(a => new Asset(
                a.GetProperty("name").GetString()!,
                a.GetProperty("browser_download_url").GetString()!,
                a.TryGetProperty("digest", out var d) && d.GetString() is { } s && s.StartsWith("sha256:")
                    ? s[7..] : null))
            .ToList();
        if (assets.Count == 0) throw new InvalidDataException("The release has no Pinecil V1 firmware.");
        return new Release(root.GetProperty("tag_name").GetString()!, assets);
    }

    public static IEnumerable<FirmwareImage> ReadImages(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip));
        foreach (var entry in archive.Entries)
        {
            // V1 files are Pinecil_*.dfu; V2 (Pinecilv2_*) must never be offered.
            if (!entry.Name.StartsWith("Pinecil_") || !entry.Name.EndsWith(".dfu")) continue;
            if (entry.Length > 1_000_000) throw new InvalidDataException($"{entry.Name} is too large.");
            using var stream = entry.Open();
            var copy = new MemoryStream();
            stream.CopyTo(copy);
            yield return new FirmwareImage(entry.Name, copy.ToArray());
        }
    }

    /// <summary>
    /// Reads a file the user picked: one .dfu or .bin, or a release .zip with several languages.
    /// Throws InvalidDataException if nothing in it can be flashed.
    /// </summary>
    public static List<FirmwareImage> ReadUserFile(string path, byte[] data)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension == ".zip")
        {
            var images = ReadImages(data)
                .Where(i => DfuSeFile.Validate(i.Data) == null)
                .Select(i => i with { FilePath = path })
                .OrderBy(i => i.Name, StringComparer.Ordinal)
                .ToList();
            return images.Count > 0 ? images
                : throw new InvalidDataException("The archive has no Pinecil V1 .dfu files.");
        }

        if (extension == ".bin") data = DfuSeFile.FromBin(data);
        if (DfuSeFile.Validate(data) is { } problem) throw new InvalidDataException(problem);
        return [new FirmwareImage(Path.GetFileName(path), data, path)];
    }

    public static async Task<(string Version, List<FirmwareImage> Images)> DownloadAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = 50_000_000 };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("PinecilUpdater", "1.0.0"));
        var release = ParseRelease(await http.GetStringAsync("https://api.github.com/repos/Ralim/IronOS/releases/latest"));
        var images = new List<FirmwareImage>();
        foreach (var asset in release.Assets)
        {
            var zip = await http.GetByteArrayAsync(asset.Url);
            if (asset.Sha256 != null && !Convert.ToHexString(SHA256.HashData(zip)).Equals(asset.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"{asset.Name} is corrupted (checksum mismatch).");
            images.AddRange(ReadImages(zip));
        }
        if (images.Count == 0) throw new InvalidDataException("No Pinecil V1 images were found in the release.");
        return (release.Version, images.OrderBy(i => i.Name, StringComparer.Ordinal).ToList());
    }
}
