#nullable enable

using System;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace TombLib.Imaging;

/// <summary>
/// Turns the rows of a PNG file into pixels: takes back the filter of each row and orders the channels as pictures have them.
/// </summary>
/// <remarks>
/// The loops are compiled for speed at once. The runtime would otherwise run them slowly through the first pictures, and an opened level has no others.
/// </remarks>
internal static class PngRows
{
    private const uint LowBits = 0x7F7F7F7F;
    private const uint HighBits = 0x80808080;

    /// <summary>Takes back the filter of a row.</summary>
    /// <param name="rows">The rows, with four more bytes at the end. The row before the filtered one is without its filter already.</param>
    /// <param name="start">The place of the row in <paramref name="rows"/>, which is the place of the number of its filter.</param>
    /// <param name="rowBytes">The length of a row with the number of its filter.</param>
    /// <param name="bytesPerPixel">The length of a pixel: 1, 3 or 4.</param>
    /// <exception cref="InvalidDataException">There is no filter of this number.</exception>
    public static void Unfilter(byte[] rows, int start, int rowBytes, int bytesPerPixel)
    {
        Span<byte> row = rows.AsSpan(start + 1, rowBytes - 1);
        ReadOnlySpan<byte> above = rows.AsSpan(start - rowBytes + 1, rowBytes - 1);
        bool isByte = bytesPerPixel == 1;

        switch (rows[start])
        {
            case 0:
                break;

            case 1 when isByte:
                SubBytes(row);
                break;

            case 1:
                SubPixels(row, bytesPerPixel);
                break;

            case 2:
                Up(row, above);
                break;

            case 3 when isByte:
                AverageBytes(row, above);
                break;

            case 3:
                AveragePixels(row, above, bytesPerPixel);
                break;

            case 4 when isByte:
                PaethBytes(row, above);
                break;

            case 4:
                PaethPixels(row, above, bytesPerPixel);
                break;

            default:
                throw new InvalidDataException("A row of the PNG file has a filter that the format does not define.");
        }
    }

    /// <summary>Orders the channels of a row of RGB pixels, which are opaque.</summary>
    /// <param name="row">The row.</param>
    /// <param name="pixels">The place for the pixels.</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void RgbToBgra(ReadOnlySpan<byte> row, Span<byte> pixels)
    {
        int source = 0;
        int target = 0;

        if (Vector128.IsHardwareAccelerated)
        {
            Vector128<byte> opaque = Vector128.Create(0xFF000000u).AsByte();

            for (; source + Vector128<byte>.Count <= row.Length; source += 12, target += 16)
            {
                Vector128<byte> four = Vector128.Shuffle(Vector128.Create(row[source..]), Vector128.Create((byte)2, 1, 0, 255, 5, 4, 3, 255, 8, 7, 6, 255, 11, 10, 9, 255));
                (four | opaque).CopyTo(pixels[target..]);
            }
        }

        for (; source < row.Length; source += 3, target += 4)
        {
            pixels[target + 3] = byte.MaxValue;
            pixels[target + 2] = row[source];
            pixels[target + 1] = row[source + 1];
            pixels[target] = row[source + 2];
        }
    }

    /// <summary>Orders the channels of a row of RGBA pixels.</summary>
    /// <param name="row">The row.</param>
    /// <param name="pixels">The place for the pixels.</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void RgbaToBgra(ReadOnlySpan<byte> row, Span<byte> pixels)
    {
        int i = 0;

        if (Vector128.IsHardwareAccelerated)
        {
            for (; i + Vector128<byte>.Count <= row.Length; i += Vector128<byte>.Count)
                Vector128.Shuffle(Vector128.Create(row[i..]), Vector128.Create((byte)2, 1, 0, 3, 6, 5, 4, 7, 10, 9, 8, 11, 14, 13, 12, 15)).CopyTo(pixels[i..]);
        }

        for (; i < row.Length; i += 4)
        {
            pixels[i + 3] = row[i + 3];
            pixels[i + 2] = row[i];
            pixels[i + 1] = row[i + 1];
            pixels[i] = row[i + 2];
        }
    }

    /// <summary>Looks up the colors of a row of palette pixels.</summary>
    /// <param name="row">The row.</param>
    /// <param name="palette">The colors, in the byte order of the pixels.</param>
    /// <param name="pixels">The place for the pixels.</param>
    /// <returns><see langword="false"/> when a pixel names a color that the palette lacks.</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static bool TryLookUp(ReadOnlySpan<byte> row, ReadOnlySpan<uint> palette, Span<byte> pixels)
    {
        Span<uint> colors = MemoryMarshal.Cast<byte, uint>(pixels);

        for (int i = 0; i < row.Length; i++)
        {
            int index = row[i];

            if (index >= palette.Length)
                return false;

            colors[i] = palette[index];
        }

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void SubBytes(Span<byte> row)
    {
        byte left = 0;

        for (int i = 0; i < row.Length; i++)
        {
            left += row[i];
            row[i] = left;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void SubPixels(Span<byte> row, int bytesPerPixel)
    {
        ref byte pixel = ref MemoryMarshal.GetReference(row);
        uint left = 0;

        for (int i = 0; i < row.Length; i += bytesPerPixel)
        {
            left = AddBytes(Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref pixel, i)), left);
            Write(ref Unsafe.Add(ref pixel, i), left, bytesPerPixel);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Up(Span<byte> row, ReadOnlySpan<byte> above)
    {
        int i = 0;

        if (Vector.IsHardwareAccelerated)
        {
            for (; i + Vector<byte>.Count <= row.Length; i += Vector<byte>.Count)
                (new Vector<byte>(row[i..]) + new Vector<byte>(above[i..])).CopyTo(row[i..]);
        }

        for (; i < row.Length; i++)
            row[i] += above[i];
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void AverageBytes(Span<byte> row, ReadOnlySpan<byte> above)
    {
        int left = 0;

        for (int i = 0; i < row.Length; i++)
        {
            left = (byte)(row[i] + ((left + above[i]) >> 1));
            row[i] = (byte)left;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void AveragePixels(Span<byte> row, ReadOnlySpan<byte> above, int bytesPerPixel)
    {
        ref byte pixel = ref MemoryMarshal.GetReference(row);
        ref byte pixelAbove = ref MemoryMarshal.GetReference(above);
        uint left = 0;

        for (int i = 0; i < row.Length; i += bytesPerPixel)
        {
            uint up = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref pixelAbove, i));

            // The mean of each pair of bytes, rounded down.
            uint mean = (left & up) + (((left ^ up) >> 1) & LowBits);

            left = AddBytes(Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref pixel, i)), mean);
            Write(ref Unsafe.Add(ref pixel, i), left, bytesPerPixel);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void PaethBytes(Span<byte> row, ReadOnlySpan<byte> above)
    {
        int left = 0;
        int upLeft = 0;

        for (int i = 0; i < row.Length; i++)
        {
            int up = above[i];
            int distanceLeft = Math.Abs(up - upLeft);
            int distanceUp = Math.Abs(left - upLeft);
            int distanceUpLeft = Math.Abs(left + up - (2 * upLeft));
            int nearest = distanceUp <= distanceUpLeft ? up : upLeft;

            if (distanceLeft <= distanceUp && distanceLeft <= distanceUpLeft)
                nearest = left;

            left = (byte)(row[i] + nearest);
            upLeft = up;
            row[i] = (byte)left;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void PaethPixels(Span<byte> row, ReadOnlySpan<byte> above, int bytesPerPixel)
    {
        ref byte pixel = ref MemoryMarshal.GetReference(row);
        ref byte pixelAbove = ref MemoryMarshal.GetReference(above);
        Vector128<short> left = default;
        Vector128<short> upLeft = default;
        Vector128<short> lowByte = Vector128.Create((short)0xFF);

        for (int i = 0; i < row.Length; i += bytesPerPixel)
        {
            Vector128<short> up = ReadChannels(ref Unsafe.Add(ref pixelAbove, i));
            Vector128<short> value = ReadChannels(ref Unsafe.Add(ref pixel, i));

            Vector128<short> fromLeft = up - upLeft;
            Vector128<short> fromUp = left - upLeft;
            Vector128<short> distanceLeft = Vector128.Abs(fromLeft);
            Vector128<short> distanceUp = Vector128.Abs(fromUp);
            Vector128<short> distanceUpLeft = Vector128.Abs(fromLeft + fromUp);
            Vector128<short> shortest = Vector128.Min(distanceUpLeft, Vector128.Min(distanceLeft, distanceUp));

            // Of equal distances the pixel to the left wins, then the one above.
            Vector128<short> nearest = Vector128.ConditionalSelect(Vector128.Equals(shortest, distanceLeft), left,
                Vector128.ConditionalSelect(Vector128.Equals(shortest, distanceUp), up, upLeft));

            left = (value + nearest) & lowByte;
            upLeft = up;

            Write(ref Unsafe.Add(ref pixel, i), Vector128.Narrow(left.AsUInt16(), left.AsUInt16()).AsUInt32().ToScalar(), bytesPerPixel);
        }
    }

    // The bytes of a pixel, and after a pixel of three bytes the first byte of what follows. It is never written back.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<short> ReadChannels(ref byte pixel)
        => Vector128.WidenLower(Vector128.CreateScalar(Unsafe.ReadUnaligned<uint>(ref pixel)).AsByte()).AsInt16();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Write(ref byte pixel, uint value, int bytesPerPixel)
    {
        if (bytesPerPixel == 4)
        {
            Unsafe.WriteUnaligned(ref pixel, value);
            return;
        }

        Unsafe.WriteUnaligned(ref pixel, (ushort)value);
        Unsafe.Add(ref pixel, 2) = (byte)(value >> 16);
    }

    // Adds each byte without a carry into the next.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint AddBytes(uint first, uint second)
        => ((first & LowBits) + (second & LowBits)) ^ ((first ^ second) & HighBits);
}
