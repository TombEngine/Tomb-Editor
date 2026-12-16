using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// Reads and writes the PNG images of the guard tests, and their pixels. It has no test framework dependency, because the Dark A/B render
/// tool uses it too.
/// </summary>
internal static class ImageFiles
{
    /// <summary>Reads the pixels of an image as 32-bit BGRA, whatever its format.</summary>
    public static byte[] ReadPixels(BitmapSource bitmap)
    {
        var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];

        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);

        return pixels;
    }

    public static void SavePng(BitmapSource bitmap, string path)
    {
        var folder = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using FileStream stream = File.Create(path);

        encoder.Save(stream);
    }

    public static BitmapSource LoadPng(string path)
    {
        using FileStream stream = File.OpenRead(path);

        var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

        return decoder.Frames[0];
    }
}
