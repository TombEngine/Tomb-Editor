using TestSupport;
using TombLib.Imaging;
using TombLib.Utils;

namespace TombLib.Data.Tests.Imaging;

/// <summary>
/// The stored checksums come from the image library that resized the textures of the suite before <see cref="ImageResampler"/> did. Atlases, preview pages
/// and the marker icons keep their pixels as long as these stay the same.
/// </summary>
[TestClass]
public class ImageResamplerTests
{
    // Shrinking, enlarging, one side only, and rows on both sides of the width where the rounding changes.
    [TestMethod]
    [DataRow(ResampleFilter.Box, 8, 6, 4, 3, "230a9c5d60194406")]
    [DataRow(ResampleFilter.Box, 61, 40, 23, 17, "3b3c5239ff8c04cc")]
    [DataRow(ResampleFilter.Box, 40, 8, 100, 20, "d6e961b656897cde")]
    [DataRow(ResampleFilter.Box, 1024, 16, 512, 8, "851879a3aa3e73fe")]
    [DataRow(ResampleFilter.Box, 1000, 12, 700, 12, "19cbf7d35dbae62e")]
    [DataRow(ResampleFilter.Box, 300, 3, 1, 1, "8a12f437d47631a8")]
    [DataRow(ResampleFilter.Bicubic, 89, 89, 44, 44, "dd30dc9a67322e08")]
    [DataRow(ResampleFilter.Bicubic, 89, 89, 11, 11, "79a17277522dde46")]
    [DataRow(ResampleFilter.Bicubic, 20, 14, 300, 33, "cbc7112b3a05d4b9")]
    public void ResizedPixelsKeepTheirStoredBytes(ResampleFilter filter, int sourceWidth, int sourceHeight, int width, int height, string checksum)
    {
        ImageC resized = ImageC.Resize(Noise(sourceWidth, sourceHeight), width, height, filter);

        Assert.AreEqual((width, height), (resized.Width, resized.Height));
        Assert.AreEqual(checksum, TextChecksum.Of(resized.ToByteArray()));
    }

    [TestMethod]
    [DataRow(16, 16)]
    [DataRow(9, 5)]
    public void ARegionOfAPageResizesLikeTheSameRegionAsAnImage(int width, int height)
    {
        ImageC page = Noise(64, 48);
        ImageC region = ImageC.CreateNew(16, 16);
        region.CopyFrom(0, 0, page, 7, 9, region.Width, region.Height);
        var pixels = new byte[width * height * ImageC.PixelSize];
        int stride = page.Width * ImageC.PixelSize;

        ImageResampler.Resize(page.ToByteArray().AsSpan(9 * stride + 7 * ImageC.PixelSize), stride, region.Width, region.Height, pixels, width, height, ResampleFilter.Box);

        CollectionAssert.AreEqual(ImageC.Resize(region, width, height).ToByteArray(), pixels);
    }

    [TestMethod]
    public void TransparentPixelsAddNoColorToTheirNeighbors()
    {
        ImageC source = ImageC.CreateNew(2, 1);
        source.SetPixel(0, 0, 200, 100, 50, 255);
        source.SetPixel(1, 0, 0, 255, 255, 0);

        ColorC pixel = ImageC.Resize(source, 1, 1).GetPixel(0, 0);

        Assert.AreEqual(new ColorC(200, 100, 50, 128), pixel);
    }

    // Random colors; about a quarter of the pixels is transparent and half is opaque.
    private static ImageC Noise(int width, int height)
    {
        var pixels = new byte[width * height * ImageC.PixelSize];
        uint state = 12345;

        for (int i = 0; i < pixels.Length; i++)
        {
            state = state * 1664525 + 1013904223;
            byte value = (byte)(state >> 24);

            if (i % ImageC.PixelSize == 3)
                value = value < 64 ? (byte)0 : value < 192 ? (byte)255 : value;

            pixels[i] = value;
        }

        return ImageC.FromByteArray(pixels, width, height);
    }
}
