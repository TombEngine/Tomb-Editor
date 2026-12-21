using System.Globalization;
using System.Text;
using TestSupport;
using TombLib.Utils;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// Deterministic text forms of a decoded <see cref="ImageC"/>: its size and a checksum of its pixels, with every pixel for a small image and a
/// checksum per band of rows for a large one, so a failing comparison says where two decodings differ.
/// </summary>
internal static class ImageDump
{
    /// <summary>Writes the size, the checksum and every pixel of an image, one line per row, each pixel as <c>RRGGBBAA</c>.</summary>
    /// <param name="image">The image.</param>
    public static string Pixels(ImageC image)
    {
        var text = new StringBuilder(Header(image)).AppendLine();

        for (int y = 0; y < image.Height; y++)
        {
            text.Append("  ").Append(y.ToString("D3", CultureInfo.InvariantCulture)).Append(':');

            for (int x = 0; x < image.Width; x++)
            {
                ColorC color = image.GetPixel(x, y);
                text.Append(' ').Append(Hex(color.R)).Append(Hex(color.G)).Append(Hex(color.B)).Append(Hex(color.A));
            }

            text.AppendLine();
        }

        return text.ToString();
    }

    /// <summary>Writes the size and the checksum of an image, and a checksum of every band of rows.</summary>
    /// <param name="image">The image.</param>
    /// <param name="bandHeight">The number of rows in a band.</param>
    public static string Bands(ImageC image, int bandHeight = 32)
    {
        var text = new StringBuilder(Header(image)).AppendLine();
        int rowSize = image.Width * ImageC.PixelSize;

        for (int y = 0; y < image.Height; y += bandHeight)
        {
            int rows = Math.Min(bandHeight, image.Height - y);

            text.Append("  rows ").Append(y).Append('-').Append(y + rows - 1).Append(": ")
                .AppendLine(TextChecksum.Of(image.ToByteArray().AsSpan(y * rowSize, rows * rowSize).ToArray()));
        }

        return text.ToString();
    }

    /// <summary>Gets the size of an image and the checksum of its pixels (the BGRA bytes, row by row from the top).</summary>
    /// <param name="image">The image.</param>
    public static string Header(ImageC image)
    {
        byte[] buffer = image.ToByteArray();
        string header = image.Width + "x" + image.Height + " pixels=" + TextChecksum.Of(buffer.AsSpan(0, image.DataSize).ToArray());

        // A decoder may hand over a buffer that is larger than the pixels; the bytes beyond them are not part of the picture.
        return buffer.Length == image.DataSize ? header : header + " buffer=" + buffer.Length;
    }

    private static string Hex(byte value)
        => value.ToString("X2", CultureInfo.InvariantCulture);
}
