using TombLib.LevelData.Compilers.Util;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The dithered pages of 16 bits are those that come out when every pixel passes its error on to all of its neighbors in turn, although only the errors that stay are calculated.</summary>
[TestClass]
public sealed class TextureDitheringTests
{
    // What each neighbor gets of the error: a row of the pixel and two below it, from four pixels to the left up to the pixel itself.
    private static readonly int[,] s_coefficients =
    {
        { 0, 0, 0, 8, 4 },
        { 2, 4, 8, 4, 2 },
        { 1, 2, 4, 2, 1 }
    };

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(1, 7)]
    [DataRow(2, 2)]
    [DataRow(4, 9)]
    [DataRow(5, 1)]
    [DataRow(16, 3)]
    [DataRow(64, 64)]
    public void ThePagesAreThoseOfEveryErrorInTurn(int width, int height)
    {
        for (int seed = 0; seed < 20; seed++)
        {
            byte[] pixels = CreatePixels(new Random(seed), width * height);
            CollectionAssert.AreEqual(PassOnEveryError(pixels, width), TextureDithering.ToHighColor(pixels, width), "Seed " + seed);
        }
    }

    // A third of the pixels is solid, a third is empty and a third is in between.
    private static byte[] CreatePixels(Random random, int count)
    {
        byte[] pixels = new byte[count * 4];
        random.NextBytes(pixels);

        for (int alpha = 3; alpha < pixels.Length; alpha += 4)
        {
            pixels[alpha] = random.Next(3) switch
            {
                0 => 0,
                1 => 255,
                _ => pixels[alpha]
            };
        }

        return pixels;
    }

    private static byte[] PassOnEveryError(byte[] pixels, int width)
    {
        var random = new Random(31459);
        int height = pixels.Length / 4 / width;
        byte[] result = new byte[pixels.Length / 2];

        for (int source = 0; source < pixels.Length / 4; source++)
        {
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 5; column++)
                {
                    int x = source % width + column - 4;
                    int y = source / width + row;

                    if (s_coefficients[row, column] > 0 && x >= 0 && y < height)
                        PassOn(pixels, result, source * 4, (y * width + x) * 4, s_coefficients[row, column], random);
                }
            }
        }

        return result;
    }

    private static void PassOn(byte[] pixels, byte[] result, int source, int target, int coefficient, Random random)
    {
        float divisor = 42 - random.Next(0, 15);
        byte alpha = pixels[target + 3];

        byte red = Add(pixels[target + 2], pixels[source + 2] % 8);
        byte green = Add(pixels[target + 1], pixels[source] % 8);
        byte blue = Add(pixels[target], pixels[source + 1] % 8);

        if (alpha is > 0 and < 255)
        {
            alpha -= (byte)random.Next(0, Math.Min((255 - alpha) / 20, alpha));
            red = (byte)(red * (alpha / 255.0f));
            green = (byte)(green * (alpha / 255.0f));
            blue = (byte)(blue * (alpha / 255.0f));
        }

        ushort color = (ushort)((alpha == 0 ? 0 : 0x8000) | (red / 8 << 10) | (green / 8 << 5) | (blue / 8));
        BitConverter.TryWriteBytes(result.AsSpan(target / 2), color);

        byte Add(byte value, int error)
        {
            int sum = MathC.Clamp(value + (int)(error * coefficient / divisor), 0, 255);
            return sum < 8 || alpha == 0 ? (byte)0 : (byte)sum;
        }
    }
}
