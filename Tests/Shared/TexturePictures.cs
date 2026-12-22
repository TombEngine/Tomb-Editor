using System;
using TombLib.Utils;

namespace TestSupport;

/// <summary>
/// Texture pages made in code for the texture analysis tests: tiles of a smooth pattern, tiles that each have their own color with a little noise, and a texture object that holds
/// such a picture without a file.
/// </summary>
internal static class TexturePictures
{
    /// <summary>Gets the gray level of a pattern that repeats every <paramref name="period"/> pixels across and down, and looks different when it is turned or mirrored.</summary>
    /// <param name="x">The column.</param>
    /// <param name="y">The row.</param>
    /// <param name="period">The period, in pixels.</param>
    /// <returns>The gray level.</returns>
    public static byte Pattern(int x, int y, int period)
    {
        double u = 2.0 * Math.PI * x / period;
        double v = 2.0 * Math.PI * y / period;

        return (byte)Math.Round(128.0 + 50.0 * Math.Sin(u) + 35.0 * Math.Sin(2.0 * v + 1.0) + 20.0 * Math.Cos(u + v + 0.5));
    }

    /// <summary>Makes a picture filled with <see cref="Pattern"/>.</summary>
    /// <param name="width">The width, in pixels.</param>
    /// <param name="height">The height, in pixels.</param>
    /// <param name="period">The period of the pattern, in pixels.</param>
    /// <returns>The picture.</returns>
    public static ImageC Patterned(int width, int height, int period)
    {
        ImageC image = ImageC.CreateNew(width, height);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte gray = Pattern(x, y, period);

                image.SetPixel(x, y, gray, gray, (byte)(255 - gray));
            }
        }

        return image;
    }

    /// <summary>
    /// Makes a page of square tiles that each have their own color, with a gentle slope and a little noise inside, so the lines between the tiles are the only strong edges.
    /// </summary>
    /// <param name="width">The width, in pixels.</param>
    /// <param name="height">The height, in pixels.</param>
    /// <param name="tileSize">The edge of a tile, in pixels.</param>
    /// <param name="seed">The seed of the colors and the noise.</param>
    /// <returns>The page.</returns>
    public static ImageC ColoredTiles(int width, int height, int tileSize, int seed = 7)
    {
        var random = new Random(seed);
        ImageC image = ImageC.CreateNew(width, height);
        int columns = (width + tileSize - 1) / tileSize;
        int rows = (height + tileSize - 1) / tileSize;
        var colors = new (int R, int G, int B)[columns * rows];

        for (int i = 0; i < colors.Length; i++)
            colors[i] = (random.Next(30, 226), random.Next(30, 226), random.Next(30, 226));

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                (int r, int g, int b) = colors[y / tileSize * columns + x / tileSize];
                int slope = (x % tileSize + y % tileSize) * 16 / tileSize;
                int noise = random.Next(-3, 4);

                image.SetPixel(x, y, Clamp(r + slope + noise), Clamp(g + noise), Clamp(b - slope + noise));
            }
        }

        return image;
    }

    /// <summary>Copies a square of a picture into a square of another picture, turned clockwise by quarter turns.</summary>
    /// <param name="source">The picture to copy from.</param>
    /// <param name="sourceX">The left edge of the square in the source.</param>
    /// <param name="sourceY">The top edge of the square in the source.</param>
    /// <param name="target">The picture to copy to.</param>
    /// <param name="targetX">The left edge of the square in the target.</param>
    /// <param name="targetY">The top edge of the square in the target.</param>
    /// <param name="size">The edge of the square, in pixels.</param>
    /// <param name="quarterTurns">The clockwise quarter turns.</param>
    public static void CopyTurned(ImageC source, int sourceX, int sourceY, ImageC target, int targetX, int targetY, int size, int quarterTurns)
    {
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                (int turnedX, int turnedY) = (x, y);

                for (int turn = 0; turn < quarterTurns; turn++)
                    (turnedX, turnedY) = (size - 1 - turnedY, turnedX);

                target.SetPixel(targetX + turnedX, targetY + turnedY, source.GetPixel(sourceX + x, sourceY + y));
            }
        }
    }

    private static byte Clamp(int value)
        => (byte)Math.Clamp(value, 0, 255);

    /// <summary>A texture that holds a picture made in code.</summary>
    public sealed class Picture : Texture
    {
        /// <summary>Makes a texture of a picture.</summary>
        /// <param name="image">The picture.</param>
        public Picture(ImageC image)
            => Image = image;

        /// <summary>Gives the texture another picture, as a reload of its file does.</summary>
        /// <param name="replacement">The new picture.</param>
        public void Replace(ImageC replacement)
            => Image = replacement;

        /// <inheritdoc />
        public override Texture Clone()
            => new Picture(Image);
    }
}
