using Nickelony.Toolkit.Imaging;
using System.Buffers.Binary;
using TombLib.Imaging;
using TombLib.Utils;

namespace TombLib.Tests.Imaging;

/// <summary>
/// The alpha rule of BMP files in the suite: a 32-bit bitmap is transparent only where its V4 or V5 header states an alpha mask, so the fourth byte
/// that old tools leave filled in a plain 32-bit bitmap does not make a level texture transparent.
/// </summary>
[TestClass]
public sealed class BmpDecoderTests
{
    private const int Width = 3;
    private const int Height = 2;

    // Blue, green, red and the fourth byte of each pixel, the bottom row first; the fourth bytes are not all zero, as an old tool may leave them.
    private static readonly byte[] s_pixels =
    [
        10, 20, 30, 0, 40, 50, 60, 7, 70, 80, 90, 128,
        100, 110, 120, 255, 130, 140, 150, 1, 160, 170, 180, 64,
    ];

    [TestMethod]
    public void APlain32BitBitmapWithBytesInTheFourthPlaceIsOpaque()
    {
        byte[] file = Bitmap(headerSize: 40, compression: 0, alphaMask: 0);

        Assert.IsFalse(BmpDecoder.StatesAlpha(file));
        AssertPixels(BmpDecoder.Instance.Decode(file, ImageDecoders.Options).Image!, keepsAlpha: false);
    }

    [TestMethod]
    public void A32BitBitmapWhoseV5HeaderStatesAnAlphaMaskKeepsItsAlpha()
    {
        byte[] file = Bitmap(headerSize: 124, compression: 3, alphaMask: 0xFF000000);

        Assert.IsTrue(BmpDecoder.StatesAlpha(file));
        AssertPixels(BmpDecoder.Instance.Decode(file, ImageDecoders.Options).Image!, keepsAlpha: true);
    }

    [TestMethod]
    public void A32BitBitmapWhoseV5HeaderHasNoAlphaMaskIsOpaque()
    {
        byte[] file = Bitmap(headerSize: 124, compression: 3, alphaMask: 0);

        Assert.IsFalse(BmpDecoder.StatesAlpha(file));
        AssertPixels(BmpDecoder.Instance.Decode(file, ImageDecoders.Options).Image!, keepsAlpha: false);
    }

    [TestMethod]
    public void LevelTexturesAndViewportTexturesReadThePlainBitmapAsOpaque()
    {
        byte[] file = Bitmap(headerSize: 40, compression: 0, alphaMask: 0);

        foreach (ImageC image in new[] { ImageC.FromStream(new MemoryStream(file)), ImageC.DecodeTexture(new MemoryStream(file)) })
        {
            Assert.AreEqual(Width, image.Width);
            Assert.AreEqual(Height, image.Height);

            ColorC topLeft = image.GetPixel(0, 0);

            Assert.AreEqual((byte)120, topLeft.R);
            Assert.AreEqual((byte)110, topLeft.G);
            Assert.AreEqual((byte)100, topLeft.B);

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                    Assert.AreEqual((byte)255, image.GetPixel(x, y).A, $"The pixel at {x}, {y} is opaque.");
            }
        }
    }

    private static void AssertPixels(RasterImage image, bool keepsAlpha)
    {
        Assert.AreEqual(Width, image.Width);
        Assert.AreEqual(Height, image.Height);

        ReadOnlySpan<byte> rgba = image.Pixels.Span;

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                // The file stores the rows from the bottom; the image holds them from the top, as red, green, blue and alpha.
                ReadOnlySpan<byte> stored = s_pixels.AsSpan(((Height - 1 - y) * Width + x) * 4, 4);
                ReadOnlySpan<byte> pixel = rgba.Slice((y * Width + x) * 4, 4);

                Assert.AreEqual(stored[2], pixel[0], $"red at {x}, {y}");
                Assert.AreEqual(stored[1], pixel[1], $"green at {x}, {y}");
                Assert.AreEqual(stored[0], pixel[2], $"blue at {x}, {y}");
                Assert.AreEqual(keepsAlpha ? stored[3] : (byte)255, pixel[3], $"alpha at {x}, {y}");
            }
        }
    }

    // A 32-bit bitmap: the file header, an information header of the given size and the pixels. A header of 108 bytes or more with the compression
    // BI_BITFIELDS (3) holds the red, green, blue and alpha masks at 40 to 56.
    private static byte[] Bitmap(int headerSize, uint compression, uint alphaMask)
    {
        int pixelStart = 14 + headerSize;
        byte[] file = new byte[pixelStart + s_pixels.Length];
        Span<byte> header = file.AsSpan(14);

        file[0] = (byte)'B';
        file[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), pixelStart);

        BinaryPrimitives.WriteInt32LittleEndian(header, headerSize);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], Width);
        BinaryPrimitives.WriteInt32LittleEndian(header[8..], Height);
        BinaryPrimitives.WriteUInt16LittleEndian(header[12..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header[14..], 32);
        BinaryPrimitives.WriteUInt32LittleEndian(header[16..], compression);
        BinaryPrimitives.WriteInt32LittleEndian(header[20..], s_pixels.Length);

        if (headerSize >= 108)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(header[40..], 0x00FF0000);
            BinaryPrimitives.WriteUInt32LittleEndian(header[44..], 0x0000FF00);
            BinaryPrimitives.WriteUInt32LittleEndian(header[48..], 0x000000FF);
            BinaryPrimitives.WriteUInt32LittleEndian(header[52..], alphaMask);

            // The color space "sRGB".
            BinaryPrimitives.WriteUInt32BigEndian(header[56..], 0x73524742);
        }

        s_pixels.CopyTo(file, pixelStart);
        return file;
    }
}
