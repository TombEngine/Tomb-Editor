#nullable enable

using System;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Util;

/// <summary>Turns texture pages into pages of 16 bits per pixel, with noise that hides the steps between the fewer colors.</summary>
/// <remarks>
/// Each pixel passes its rounding error on to eleven pixels: itself, the one on its left, and five in each of the two rows below, as far as they are on the pages. The errors do not add up. Each one
/// starts from the picture as it was and replaces the result before it, so what stays is the error that the pixel on the right passes on, or the pixel's own at the right edge. Only that one is
/// calculated here. The random numbers of the others are still drawn, because every later number depends on how many were drawn before it.
/// </remarks>
internal static class TextureDithering
{
    // The seed of the noise. The same pages always have to give the same level file.
    private const int Seed = 31459;

    // The parts of the error that a pixel passes on to the one on its left and to itself.
    private const int LeftCoefficient = 8;
    private const int OwnCoefficient = 4;

    // How far to the left of a pixel its error reaches in the rows below, and how many rows that are.
    private const int ReachBelow = 4;
    private const int RowsBelow = 2;

    /// <summary>Converts pages.</summary>
    /// <param name="textureData">The pixels, with blue, green, red and alpha in a byte each.</param>
    /// <param name="pageSize">The number of pixels in a row.</param>
    /// <returns>The pixels in 16 bits: one bit of alpha, then five bits of red, green and blue each.</returns>
    public static byte[] ToHighColor(byte[] textureData, int pageSize)
    {
        var random = new Random(Seed);
        int pixelCount = textureData.Length / 4;
        int height = pixelCount / pageSize;
        byte[] result = new byte[pixelCount * 2];

        for (int pixel = 0; pixel < pixelCount; pixel++)
        {
            (int y, int x) = Math.DivRem(pixel, pageSize);

            if (y >= height)
                break;

            if (x > 0)
                Write(textureData, result, pixel - 1, pixel, LeftCoefficient, random);

            if (x == pageSize - 1)
                Write(textureData, result, pixel, pixel, OwnCoefficient, random);
            else
                Skip(textureData, pixel, 1, random);

            int reach = Math.Min(x, ReachBelow);

            for (int row = 1; row <= RowsBelow && y + row < height; row++)
                Skip(textureData, pixel + row * pageSize - reach, reach + 1, random);
        }

        return result;
    }

    // Draws the random numbers of results that a later one replaces: one for each, and one more for a pixel that is partly transparent.
    private static void Skip(byte[] textureData, int firstPixel, int count, Random random)
    {
        for (int pixel = firstPixel; pixel < firstPixel + count; pixel++)
        {
            random.Next();

            if (textureData[pixel * 4 + 3] is > 0 and < 255)
                random.Next();
        }
    }

    private static void Write(byte[] textureData, byte[] result, int pixel, int source, int coefficient, Random random)
    {
        // Add some noise to the coefficient to reduce banding.
        float divisor = 42 - random.Next(0, 15);

        // The error of blue goes to green and the one of green to blue. The files of all levels are made that way.
        int redError = (int)(GetError(textureData[source * 4 + 2]) * coefficient / divisor);
        int greenError = (int)(GetError(textureData[source * 4]) * coefficient / divisor);
        int blueError = (int)(GetError(textureData[source * 4 + 1]) * coefficient / divisor);

        byte alpha = textureData[pixel * 4 + 3];
        byte red = AddError(textureData[pixel * 4 + 2], redError, alpha);
        byte green = AddError(textureData[pixel * 4 + 1], greenError, alpha);
        byte blue = AddError(textureData[pixel * 4], blueError, alpha);

        if (alpha is > 0 and < 255)
        {
            // Convert true alpha to brightness, with slight noise to prevent banding.
            alpha -= (byte)random.Next(0, MathC.Clamp((255 - alpha) / 20, 0, alpha));
            red = (byte)(red * (alpha / 255.0f));
            green = (byte)(green * (alpha / 255.0f));
            blue = (byte)(blue * (alpha / 255.0f));
        }

        int color = (alpha == 0 ? 0 : 0x8000) | (red / 8 << 10) | (green / 8 << 5) | (blue / 8);

        result[pixel * 2] = (byte)color;
        result[pixel * 2 + 1] = (byte)(color >> 8);
    }

    // What the lower three bits of a color lose.
    private static int GetError(byte color) => color & 7;

    private static byte AddError(byte color, int error, byte alpha)
    {
        byte result = (byte)MathC.Clamp(color + error, 0, 255);

        return result < 8 || alpha == 0 ? (byte)0 : result;
    }
}
