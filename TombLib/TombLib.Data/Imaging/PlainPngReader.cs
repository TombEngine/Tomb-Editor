#nullable enable

using Nickelony.Toolkit.Imaging;
using System;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;

namespace TombLib.Imaging;

/// <summary>
/// Reads the PNG files that textures are nearly always saved as, straight into the pixels of a picture: 8 bits for each channel, not interlaced, in RGB, RGBA or palette colors.
/// </summary>
/// <remarks>
/// It gives the pixels that <see cref="ImageDecoders"/> give, in a fraction of the time. It never says what is wrong with a file: a file of another kind, a damaged one and one with anything
/// unusual in it are all left to <see cref="ImageDecoders"/>, which either read it or say why they do not.
/// </remarks>
internal static class PlainPngReader
{
    private const int SignatureBytes = 8;
    private const int HeaderBytes = 13;

    // Length, type and checksum.
    private const int ChunkFrameBytes = 12;

    // What is unpacked at once: enough that few calls are needed, and little enough to stay in the cache of the processor.
    private const int BatchBytes = 64 * 1024;

    // The most that one packed byte can hold. An image that needs more is damaged, and gets no memory.
    private const int MaxDeflateRatio = 1032;

    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Reads a PNG file.</summary>
    /// <param name="data">The complete content of the file.</param>
    /// <param name="width">The width of the picture.</param>
    /// <param name="height">The height of the picture.</param>
    /// <param name="pixels">The rows of the picture from the top, in the order blue, green, red, alpha.</param>
    /// <returns><see langword="false"/> when the file is not one of those that this class reads.</returns>
    public static bool TryRead(ReadOnlySpan<byte> data, out int width, out int height, [NotNullWhen(true)] out byte[]? pixels)
    {
        width = 0;
        height = 0;
        pixels = null;

        if (!TryReadChunks(data, out Content content))
            return false;

        try
        {
            pixels = ReadPixels(content);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException)
        {
            return false;
        }

        width = content.Width;
        height = content.Height;
        return pixels is not null;
    }

    private static bool TryReadChunks(ReadOnlySpan<byte> data, out Content content)
    {
        content = default;

        if (!data.StartsWith(Signature))
            return false;

        ReadOnlySpan<byte> palette = default;
        ReadOnlySpan<byte> paletteAlpha = default;
        using var packed = new MemoryStream();
        bool hasHeader = false;
        int position = SignatureBytes;

        while (true)
        {
            if (data.Length - position < ChunkFrameBytes)
                return false;

            uint length = BinaryPrimitives.ReadUInt32BigEndian(data[position..]);

            if (length > data.Length - position - ChunkFrameBytes)
                return false;

            ReadOnlySpan<byte> typeAndBody = data.Slice(position + 4, 4 + (int)length);
            ReadOnlySpan<byte> type = typeAndBody[..4];
            ReadOnlySpan<byte> body = typeAndBody[4..];

            position += ChunkFrameBytes + (int)length;

            if (PngChecksum.Of(typeAndBody) != BinaryPrimitives.ReadUInt32BigEndian(data[(position - 4)..]))
                return false;

            if (!hasHeader)
            {
                if (!type.SequenceEqual("IHDR"u8) || !TryReadHeader(body, out content))
                    return false;

                hasHeader = true;
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                // Nearly every byte of the file is in these chunks.
                if (packed.Capacity == 0)
                    packed.Capacity = data.Length;

                packed.Write(body);
            }
            else if (type.SequenceEqual("IEND"u8))
            {
                break;
            }
            else if (type.SequenceEqual("PLTE"u8) && content.HasPalette)
            {
                palette = body;
            }
            else if (type.SequenceEqual("tRNS"u8) && content.HasPalette)
            {
                paletteAlpha = body;
            }
            else if ((type[0] & 0x20) == 0 || type.SequenceEqual("tRNS"u8))
            {
                // A chunk that can change how the pixels are read.
                return false;
            }
        }

        if (content.HasPalette && !TryReadPalette(palette, paletteAlpha, out content.Palette))
            return false;

        content.Packed = packed.GetBuffer();
        content.PackedLength = (int)packed.Length;

        return (long)content.RowBytes * content.Height <= ((long)content.PackedLength * MaxDeflateRatio) + 1024;
    }

    private static bool TryReadHeader(ReadOnlySpan<byte> body, out Content content)
    {
        content = default;

        if (body.Length != HeaderBytes)
            return false;

        uint width = BinaryPrimitives.ReadUInt32BigEndian(body);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(body[4..]);

        if (width < 1 || width > RasterImage.MaxSize || height < 1 || height > RasterImage.MaxSize)
            return false;

        // The depth, and the compression, filter and interlace method.
        if (body[8] != 8 || body[10] != 0 || body[11] != 0 || body[12] != 0)
            return false;

        content.Width = (int)width;
        content.Height = (int)height;

        content.BytesPerPixel = body[9] switch
        {
            2 => 3,
            3 => 1,
            6 => 4,
            _ => 0
        };

        return content.BytesPerPixel != 0;
    }

    private static bool TryReadPalette(ReadOnlySpan<byte> colors, ReadOnlySpan<byte> alpha, out uint[] palette)
    {
        int count = colors.Length / 3;

        palette = [];

        if (count == 0 || count > 256 || colors.Length % 3 != 0)
            return false;

        palette = new uint[count];

        for (int i = 0; i < count; i++)
        {
            uint opacity = i < alpha.Length ? alpha[i] : byte.MaxValue;
            palette[i] = colors[(i * 3) + 2] | ((uint)colors[(i * 3) + 1] << 8) | ((uint)colors[i * 3] << 16) | (opacity << 24);
        }

        return true;
    }

    // Gives nothing when a pixel names a color that the palette lacks.
    private static byte[]? ReadPixels(in Content content)
    {
        int rowBytes = content.RowBytes;
        int batchRows = Math.Clamp(BatchBytes / rowBytes, 1, content.Height);

        // The row before the batch comes first. The end is there for the last pixel, which is read as four bytes.
        byte[] rows = new byte[((batchRows + 1) * rowBytes) + sizeof(uint)];
        byte[] pixels = GC.AllocateUninitializedArray<byte>(content.Width * content.Height * 4);
        int pixelRowBytes = content.Width * 4;

        using var packed = new MemoryStream(content.Packed, 0, content.PackedLength, writable: false);
        using var unpacked = new ZLibStream(packed, CompressionMode.Decompress);

        for (int y = 0; y < content.Height; y += batchRows)
        {
            int count = Math.Min(batchRows, content.Height - y);

            unpacked.ReadExactly(rows, rowBytes, count * rowBytes);

            for (int i = 1; i <= count; i++)
            {
                PngRows.Unfilter(rows, i * rowBytes, rowBytes, content.BytesPerPixel);

                ReadOnlySpan<byte> row = rows.AsSpan((i * rowBytes) + 1, rowBytes - 1);
                Span<byte> destination = pixels.AsSpan((y + i - 1) * pixelRowBytes, pixelRowBytes);

                if (content.HasPalette)
                {
                    if (!PngRows.TryLookUp(row, content.Palette, destination))
                        return null;
                }
                else if (content.BytesPerPixel == 3)
                {
                    PngRows.RgbToBgra(row, destination);
                }
                else
                {
                    PngRows.RgbaToBgra(row, destination);
                }
            }

            rows.AsSpan(count * rowBytes, rowBytes).CopyTo(rows);
        }

        return pixels;
    }

    // What the chunks say, before the pixels are unpacked.
    private struct Content
    {
        public int Width;
        public int Height;
        public int BytesPerPixel;
        public uint[] Palette;
        public byte[] Packed;
        public int PackedLength;

        public readonly bool HasPalette => BytesPerPixel == 1;

        // Each row starts with the number of its filter.
        public readonly int RowBytes => 1 + (Width * BytesPerPixel);
    }
}
