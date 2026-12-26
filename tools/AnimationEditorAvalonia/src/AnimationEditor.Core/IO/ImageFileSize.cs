using System;
using System.IO;
using static System.Buffers.Binary.BinaryPrimitives;

namespace AnimationEditor.Core.IO;

/// <summary>
/// Reads an image's size from the header of a PNG, JPEG, GIF, BMP or WebP, so Core needs no image decoder. The size is that of the
/// stored picture, which is what gets drawn: a JPEG's Exif rotation is not applied.
/// </summary>
public static class ImageFileSize
{
    private const int HeaderLength = 32;

    /// <summary>The size, or null when the file is missing, unreadable, none of those formats, or has no area.</summary>
    public static (int Width, int Height)? Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> h = stackalloc byte[HeaderLength];
            h.Clear();
            int read = stream.ReadAtLeast(h, HeaderLength, throwOnEndOfStream: false);

            // End is where the size's last byte is, since a file cut off inside it would give a wrong one.
            var ((width, height), end) =
                h[0] == 0x89 && h[1..4].SequenceEqual("PNG"u8) ? ((ReadInt32BigEndian(h[16..]), ReadInt32BigEndian(h[20..])), 24)
                : h[0] == 0xFF && h[1] == 0xD8 ? (Jpeg(stream), 0)
                : h.StartsWith("GIF8"u8) ? (Gif(stream, h), 10)
                : h.StartsWith("BM"u8) ? (Bmp(h), IsOldBmp(h) ? 22 : 26)
                : h.StartsWith("RIFF"u8) && h[8..].StartsWith("WEBP"u8) ? (WebP(h), h[12..].StartsWith("VP8L"u8) ? 25 : 30)
                : ((0, 0), 0);
            return read >= end && width > 0 && height > 0 ? (width, height) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // The size is in the frame header, after segments of any length (an Exif one can hold a thumbnail with a size of its own).
    private static (int, int) Jpeg(FileStream stream)
    {
        stream.Position = 2;
        Span<byte> segment = stackalloc byte[7];
        while (stream.ReadByte() == 0xFF)
        {
            int marker;
            do marker = stream.ReadByte(); while (marker == 0xFF);
            if (marker is 0xD9 or 0xDA) break;
            bool isFrameHeader = marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC);
            stream.ReadExactly(isFrameHeader ? segment : segment[..2]);
            if (isFrameHeader) return (ReadUInt16BigEndian(segment[5..]), ReadUInt16BigEndian(segment[3..]));
            stream.Position += ReadUInt16BigEndian(segment) - 2;
        }
        return (0, 0);
    }

    // Decoders grow the picture to hold its first image when that reaches past the size in the header.
    private static (int, int) Gif(FileStream stream, ReadOnlySpan<byte> h)
    {
        int colorTable = (h[10] & 0x80) == 0 ? 0 : 3 << (h[10] & 7) + 1;
        stream.Position = 13 + colorTable;
        int block;
        while ((block = stream.ReadByte()) == 0x21)
        {
            stream.ReadByte(); // the kind of extension
            for (int length = stream.ReadByte(); length > 0; length = stream.ReadByte()) stream.Position += length;
        }
        Span<byte> image = stackalloc byte[8]; // left, top, width, height
        if (block == 0x2C) stream.ReadExactly(image);
        else image.Clear();
        return (Math.Max(ReadUInt16LittleEndian(h[6..]), ReadUInt16LittleEndian(image) + ReadUInt16LittleEndian(image[4..])),
            Math.Max(ReadUInt16LittleEndian(h[8..]), ReadUInt16LittleEndian(image[2..]) + ReadUInt16LittleEndian(image[6..])));
    }

    // A negative height means the rows are stored from the top. The oldest header, 12 bytes long, has 16-bit sizes.
    private static bool IsOldBmp(ReadOnlySpan<byte> h) => ReadInt32LittleEndian(h[14..]) == 12;

    private static (int, int) Bmp(ReadOnlySpan<byte> h)
    {
        if (IsOldBmp(h)) return (ReadUInt16LittleEndian(h[18..]), ReadUInt16LittleEndian(h[20..]));
        int height = ReadInt32LittleEndian(h[22..]);
        return (ReadInt32LittleEndian(h[18..]), height == int.MinValue ? 0 : Math.Abs(height));
    }

    private static (int, int) WebP(ReadOnlySpan<byte> h)
    {
        var chunk = h[12..];
        if (chunk.StartsWith("VP8X"u8)) return (1 + (h[24] | h[25] << 8 | h[26] << 16), 1 + (h[27] | h[28] << 8 | h[29] << 16));
        if (chunk.StartsWith("VP8 "u8)) return (ReadUInt16LittleEndian(h[26..]) & 0x3FFF, ReadUInt16LittleEndian(h[28..]) & 0x3FFF);
        if (!chunk.StartsWith("VP8L"u8)) return (0, 0);
        uint bits = ReadUInt32LittleEndian(h[21..]);
        return (1 + (int)(bits & 0x3FFF), 1 + (int)(bits >> 14 & 0x3FFF));
    }
}
