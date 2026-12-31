using System.Buffers.Binary;
using TombLib.Imaging;
using TombLib.Utils;

namespace TombLib.Tests.Utils;

[TestClass]
public sealed class ImageCTests
{
    [TestMethod]
    [DataRow(".png", "89504E47")]
    [DataRow(".bmp", "424D")]
    [DataRow(".dib", "424D")]
    [DataRow(".jpg", "FFD8")]
    [DataRow(".jfif", "FFD8")]
    public void ExportedTexturesKeepFormatDimensionsAndChannelOrder(string extension, string signature)
    {
        var directory = Directory.CreateTempSubdirectory();

        try
        {
            var path = Path.Combine(directory.FullName, "texture" + extension);
            var source = ImageC.CreateNew(32, 16);

            for (int y = 0; y < source.Height; y++)
            {
                for (int x = 0; x < source.Width; x++)
                    source.SetPixel(x, y, 210, 80, 35);
            }

            source.SaveToFile(path);
            var bytes = File.ReadAllBytes(path);
            Assert.IsTrue(bytes.AsSpan().StartsWith(Convert.FromHexString(signature)));
            var loaded = ImageC.FromFile(path);
            Assert.AreEqual(source.Width, loaded.Width);
            Assert.AreEqual(source.Height, loaded.Height);
            var pixel = loaded.GetPixel(10, 4);
            Assert.AreEqual(210.0, pixel.R, 4.0);
            Assert.AreEqual(80.0, pixel.G, 4.0);
            Assert.AreEqual(35.0, pixel.B, 4.0);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [TestMethod]
    public void AtlasDownsamplingPreservesAlphaAndLeavesTheOriginalTextureIntact()
    {
        var source = ImageC.CreateNew(2, 1);
        source.SetPixel(0, 0, 255, 0, 0);
        source.SetPixel(1, 0, 0, 0, 255, 0);
        var original = source.ToByteArray().ToArray();
        var result = ImageC.Resize(source, 1, 1);
        var pixel = result.GetPixel(0, 0);

        Assert.AreEqual(255, (int)pixel.R);
        Assert.AreEqual(0, (int)pixel.B);
        Assert.AreEqual(127.5, pixel.A, 0.5);
        CollectionAssert.AreEqual(original, source.ToByteArray());
    }

    // Saved pictures leave the program with their colors intact, also where the alpha, which JPEG does not hold, is zero.
    [TestMethod]
    public void AJpegFileKeepsTheColorsUnderATransparentAlpha()
    {
        ImageC source = ImageC.CreateNew(16, 16);

        for (int y = 0; y < source.Height; y++)
        {
            for (int x = 0; x < source.Width; x++)
                source.SetPixel(x, y, 210, 80, 35, 0);
        }

        ColorC pixel = ImageC.DecodeTexture(new MemoryStream(SkiaJpegEncoder.Instance.Encode(source))).GetPixel(8, 8);

        Assert.AreEqual(210.0, pixel.R, 2.0);
        Assert.AreEqual(80.0, pixel.G, 2.0);
        Assert.AreEqual(35.0, pixel.B, 2.0);
        Assert.AreEqual((byte)255, pixel.A);
    }

    // The Toolkit reads grayscale, RGB and CMYK PSD files; a PSD file in another color mode that bzPSD read before, such as Lab, still loads.
    [TestMethod]
    public void APsdFileInLabModeIsReadByTheReaderItAlwaysHad()
    {
        // Two by one pixels: white (lightness 255, a and b neutral at 128) and black.
        byte[] psd = LabPsd(width: 2, height: 1, lightness: [255, 0], a: [128, 128], b: [128, 128]);

        ImageC image = ImageC.FromStream(new MemoryStream(psd));

        Assert.AreEqual(2, image.Width);
        Assert.AreEqual(1, image.Height);

        ColorC white = image.GetPixel(0, 0);
        ColorC black = image.GetPixel(1, 0);

        Assert.IsTrue(white.R > 245 && white.G > 245 && white.B > 245, $"The first pixel is white: {white.R}, {white.G}, {white.B}.");
        // bzPSD converts Lab to RGB with its own formula, which lifts black to a dark gray.
        Assert.IsTrue(black.R < 64 && black.G < 64 && black.B < 64, $"The second pixel is near black: {black.R}, {black.G}, {black.B}.");
        Assert.AreEqual((byte)255, white.A);
    }

    // A flat PSD file in Lab mode (9) with three channels of 8 bits, a resolution resource, no layers, and raw image data.
    private static byte[] LabPsd(int width, int height, byte[] lightness, byte[] a, byte[] b)
    {
        using var stream = new MemoryStream();

        stream.Write("8BPS"u8);
        WriteUInt16(stream, 1);
        stream.Write(new byte[6]);
        WriteUInt16(stream, 3);
        WriteUInt32(stream, height);
        WriteUInt32(stream, width);
        WriteUInt16(stream, 8);
        WriteUInt16(stream, 9);

        // No color mode data.
        WriteUInt32(stream, 0);

        // The image resources: the resolution (1005) at 72 dots per inch, in a block of 12 bytes of header and 16 of data.
        WriteUInt32(stream, 12 + 16);
        stream.Write("8BIM"u8);
        WriteUInt16(stream, 1005);
        WriteUInt16(stream, 0);
        WriteUInt32(stream, 16);
        WriteUInt32(stream, 72 << 16);
        WriteUInt16(stream, 1);
        WriteUInt16(stream, 1);
        WriteUInt32(stream, 72 << 16);
        WriteUInt16(stream, 1);
        WriteUInt16(stream, 1);

        // The layer and mask section, as image editors write it with no layers: an empty layer section and an empty global mask.
        WriteUInt32(stream, 8);
        WriteUInt32(stream, 0);
        WriteUInt32(stream, 0);

        // The merged image, uncompressed, one plane per channel.
        WriteUInt16(stream, 0);
        stream.Write(lightness);
        stream.Write(a);
        stream.Write(b);

        return stream.ToArray();
    }

    private static void WriteUInt16(Stream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)value);
        stream.Write(bytes);
    }

    private static void WriteUInt32(Stream stream, long value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, (uint)value);
        stream.Write(bytes);
    }
}
