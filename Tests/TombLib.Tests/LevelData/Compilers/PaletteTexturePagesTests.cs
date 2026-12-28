using System.Drawing;
using System.Security.Cryptography;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The texture pages of 256 colors are those that came out when each pixel of a bitmap went into the tree of colors by itself. The numbers in the tests were written down from that code.
/// </summary>
[TestClass]
public sealed class PaletteTexturePagesTests
{
    private const int PageWidth = 256;

    // Empty in black and in white, solid, half transparent, nearly transparent, and two colors that differ by one.
    private static readonly uint[] s_fewColors = [0x00000000, 0xFF102030, 0x80FFFFFF, 0xFFFFFFFF, 0x01C08040, 0xFF102031, 0x00FFFFFF, 0xFFC00000];

    [TestMethod]
    [DataRow(0, new byte[] { 0, 2, 1, 5, 0, 3, 0, 4 }, "00000020202004080C04080C3000003F3F3F")]
    [DataRow(3, new byte[] { 0, 5, 4, 8, 3, 6, 0, 7 }, "00000001020302040600000020202004080C04080C3000003F3F3F")]
    public void FewColorsKeepAColorEach(int fixedColors, byte[] expectedPixels, string expectedPalette)
    {
        (byte[] pixels, byte[] palette) = Reduce(1, i => s_fewColors[i % s_fewColors.Length], fixedColors);

        for (int i = 0; i < pixels.Length; i++)
            Assert.AreEqual(expectedPixels[i % expectedPixels.Length], pixels[i], "Pixel " + i);

        Assert.AreEqual(expectedPalette.PadRight(palette.Length * 2, '0'), Convert.ToHexString(palette));
    }

    [TestMethod]
    [DataRow(0, "8919811E3DE6374DD25D64E6DB8A45344C4FE284386518FC52F16BC491C69C86", "FAC2BED2C867CF819E2519F71E8DFF7384C617C4D04AFDE83B7B4C4F6FF8117D")]
    [DataRow(17, "4279EF4EC8D6DB4DBD0ED5B8F4AD00E5302B1E06D5846D63964EB2EBE97635F7", "37DFEFFF2E7D01DD61ADE9AC7CB3DAC6D820300799D69D6934EE8961DC2DE667")]
    public void AGradientOfTooManyColorsIsReducedAsBefore(int fixedColors, string expectedPixels, string expectedPalette)
        => AssertHashes(4, static i => 0xFF000000 | ((uint)(i % 256) << 16) | ((uint)(i * 7 % 256) << 8) | (uint)(i / 256 * 64), fixedColors, expectedPixels, expectedPalette);

    [TestMethod]
    [DataRow(0, "45531799D69687CB1D9C8D469F4B3842CD239A5C8336B5E5CDCCF8917B3F5F84", "91902465CE92AE7E034CA39DD7AF4B68BF3615A3ABE25BFFE2B477766E9BA9D3")]
    [DataRow(1, "869B5FD9AE4CF469960F2A656BB8127988DC8F154BC1281896CAD62A48ABF4ED", "13B6A0D9E61607CF7523C400D81DE8E762E7DC43EEFB6F19C465D8F2A25F1EAF")]
    public void NoiseWithAnyAlphaIsReducedAsBefore(int fixedColors, string expectedPixels, string expectedPalette)
        => AssertHashes(8, static i => unchecked((uint)i * 2654435761), fixedColors, expectedPixels, expectedPalette);

    private static void AssertHashes(int rows, Func<int, uint> getPixel, int fixedColors, string expectedPixels, string expectedPalette)
    {
        (byte[] pixels, byte[] palette) = Reduce(rows, getPixel, fixedColors);

        Assert.AreEqual(expectedPixels, Convert.ToHexString(SHA256.HashData(pixels)), "The pixels.");
        Assert.AreEqual(expectedPalette, Convert.ToHexString(SHA256.HashData(palette)), "The palette.");
    }

    // The palette is given as red, green and blue of each color.
    private static (byte[] Pixels, byte[] Palette) Reduce(int rows, Func<int, uint> getPixel, int fixedColors)
    {
        byte[] picture = new byte[PageWidth * rows * 4];

        for (int i = 0; i < PageWidth * rows; i++)
            BitConverter.TryWriteBytes(picture.AsSpan(i * 4), getPixel(i));

        List<Color> colors = [.. Enumerable.Range(0, fixedColors).Select(static i => Color.FromArgb(i, 2 * i, 3 * i))];
        byte[] pixels = LevelCompilerClassicTR.PackTextureMap32To8Bit(picture, colors, out tr_color[] palette);

        return (pixels, [.. palette.SelectMany(static color => new[] { color.Red, color.Green, color.Blue })]);
    }
}
