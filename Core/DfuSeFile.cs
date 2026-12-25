using System.Buffers.Binary;
using System.Text;

namespace PinecilUpdater.Core;

/// <summary>Checks that a .dfu file is a Pinecil V1 image before anything is written.</summary>
public static class DfuSeFile
{
    public const int VendorId = 0x28E9, ProductId = 0x0189;
    private const uint FlashStart = 0x08000000, FlashEnd = 0x08020000; // 128 KiB

    /// <summary>Returns null if the image is fine, otherwise why it was rejected.</summary>
    public static string? Validate(byte[] data)
    {
        const int prefix = 11, suffix = 16, targetPrefix = 274;
        if (data.Length < prefix + suffix || Encoding.ASCII.GetString(data, 0, 5) != "DfuSe")
            return "This is not a DfuSe (.dfu) file.";

        var tail = data.AsSpan(data.Length - suffix);
        if (!tail.Slice(8, 3).SequenceEqual("UFD"u8))
            return "The DFU suffix is missing. The file may be cut off.";
        if (BinaryPrimitives.ReadUInt32LittleEndian(tail[12..]) != Crc(data.AsSpan(0, data.Length - 4)))
            return "The checksum does not match. Download the file again.";
        int product = BinaryPrimitives.ReadUInt16LittleEndian(tail[2..]);
        int vendor = BinaryPrimitives.ReadUInt16LittleEndian(tail[4..]);
        if (vendor != VendorId || product != ProductId)
            return $"This image is for USB device {vendor:x4}:{product:x4}, not a Pinecil V1.";

        long end = data.Length - suffix, at = prefix;
        var elements = 0;
        for (var target = 0; target < data[10]; target++)
        {
            if (at + targetPrefix > end) return "The file is damaged.";
            var count = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan((int)at + 270));
            at += targetPrefix;
            for (uint i = 0; i < count; i++, elements++)
            {
                if (at + 8 > end) return "The file is damaged.";
                var address = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan((int)at));
                var size = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan((int)at + 4));
                at += 8;
                if (size > end - at) return "The file is damaged.";
                if (address < FlashStart || (long)address + size > FlashEnd)
                    return $"The image writes outside the Pinecil V1 flash (0x{address:x8}).";
                at += size;
            }
        }
        return elements > 0 && at == end ? null : "The file is damaged.";
    }

    /// <summary>CRC-32 as used by the DFU suffix (no final inversion).</summary>
    private static uint Crc(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++) crc = (crc >> 1) ^ (0xEDB88320u & (0u - (crc & 1)));
        }
        return crc;
    }
}
