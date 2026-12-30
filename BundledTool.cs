namespace PinecilUpdater;

/// <summary>Unpacks the dfu-util embedded in the exe, so the exe works on its own.</summary>
internal static class BundledTool
{
    public static string Extract()
    {
        var assembly = typeof(BundledTool).Assembly;
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PinecilUpdater", "dfu-util");
        Directory.CreateDirectory(folder);

        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("tools/")))
        {
            using var source = assembly.GetManifestResourceStream(name)!;
            using var memory = new MemoryStream();
            source.CopyTo(memory);
            var bytes = memory.ToArray();
            var path = Path.Combine(folder, Path.GetFileName(name));
            // Rewrite anything that differs from what this build shipped.
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
                File.WriteAllBytes(path, bytes);
        }

        return Path.Combine(folder, "dfu-util.exe");
    }
}
