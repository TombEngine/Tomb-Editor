using System.Windows.Media;
using System.Windows.Media.Imaging;
using TestSupport;
using TombLib.Icons;

namespace TombLib.Test;

/// <summary>
/// Reads the PNG buckets that the icon pipeline writes to <c>TombLib.Icons/Png</c>. No application loads them: they stay checked in as pipeline output,
/// and the tests compare them with the vectors.
/// </summary>
internal static class IconBitmaps
{
    /// <summary>Gets the file of the bucket of an icon.</summary>
    /// <param name="id">The icon.</param>
    /// <param name="bucket">The scale, 1 to 4.</param>
    /// <returns>The full path of the PNG file.</returns>
    public static string BucketPath(IconId id, int bucket)
        => Path.Combine(RepositoryLocator.FindRoot(), "TombLib", "TombLib.Icons", "Png", $"@{bucket}x", id.Path.Replace('/', Path.DirectorySeparatorChar) + ".png");

    /// <summary>Reads the bucket of an icon.</summary>
    /// <param name="id">The icon.</param>
    /// <param name="bucket">The scale, 1 to 4.</param>
    /// <returns>The pixels of the bucket.</returns>
    public static IconBucket LoadBucket(IconId id, int bucket)
    {
        string path = BucketPath(id, bucket);

        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var converted = new FormatConvertedBitmap(decoder.Frames[0], PixelFormats.Bgra32, null, 0.0);
        var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];

        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);

        return new IconBucket(converted.PixelWidth, converted.PixelHeight, pixels);
    }
}

/// <summary>The decoded pixels of one PNG bucket, in the order blue, green, red, alpha.</summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="Pixels">Four bytes for every pixel, row by row.</param>
internal sealed record IconBucket(int Width, int Height, byte[] Pixels)
{
    /// <summary>Gets the alpha of a pixel.</summary>
    /// <param name="x">The column.</param>
    /// <param name="y">The row.</param>
    /// <returns>The alpha, 0 to 255.</returns>
    public byte AlphaAt(int x, int y)
        => Pixels[((y * Width) + x) * 4 + 3];
}
