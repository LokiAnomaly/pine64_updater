using System.Buffers.Binary;
using System.IO;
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

    /// <summary>
    /// Packs a raw .bin into a DfuSe image at the start of flash, so it is flashed like a .dfu.
    /// A .bin names no device, so only its size and first instruction can be checked.
    /// </summary>
    public static byte[] FromBin(byte[] bin)
    {
        if (bin.Length > FlashEnd - FlashStart)
            throw new InvalidDataException("This .bin is larger than the Pinecil V1 flash.");
        // Pinecil V1 firmware starts with a RISC-V jump (j / jal x0).
        if (bin.Length < 4 || bin[0] != 0x6F || (bin[1] & 0x0F) != 0)
            throw new InvalidDataException("This .bin does not look like Pinecil V1 firmware.");

        const int prefix = 11, targetPrefix = 274, element = 8, suffix = 16;
        var data = new byte[prefix + targetPrefix + element + bin.Length + suffix];
        var span = data.AsSpan();
        "DfuSe\u0001"u8.CopyTo(span);
        BinaryPrimitives.WriteUInt32LittleEndian(span[6..], (uint)(data.Length - suffix));
        span[10] = 1; // one target, alternate setting 0

        var target = span[prefix..];
        "Target"u8.CopyTo(target);
        BinaryPrimitives.WriteUInt32LittleEndian(target[266..], (uint)(element + bin.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(target[270..], 1);
        BinaryPrimitives.WriteUInt32LittleEndian(target[targetPrefix..], FlashStart);
        BinaryPrimitives.WriteUInt32LittleEndian(target[(targetPrefix + 4)..], (uint)bin.Length);
        bin.CopyTo(target[(targetPrefix + element)..]);

        var tail = span[^suffix..];
        BinaryPrimitives.WriteUInt16LittleEndian(tail[2..], ProductId);
        BinaryPrimitives.WriteUInt16LittleEndian(tail[4..], VendorId);
        BinaryPrimitives.WriteUInt16LittleEndian(tail[6..], 0x011A);
        "UFD"u8.CopyTo(tail[8..]);
        tail[11] = suffix;
        BinaryPrimitives.WriteUInt32LittleEndian(tail[12..], Crc(span[..^4]));
        return data;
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
