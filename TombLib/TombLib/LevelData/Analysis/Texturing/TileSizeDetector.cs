#nullable enable

using System;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// Finds the size of the square tiles that a texture page is made of (64 or 128 pixels, or an odd size such as 48 or 96) from the picture itself: where two unrelated tiles meet, the
/// color jumps along the whole line, while inside a tile it changes little from one pixel to the next.
/// </summary>
/// <remarks>
/// For every candidate size the mean color change across its grid lines (only lines with a whole tile on both sides) is compared with the mean change across the middle lines of its
/// tiles and with the mean change everywhere else. A multiple of the real size has real grid lines in the middle of its tiles, so it scores low; a fraction of it has half of its lines
/// inside tiles. The size with the highest score wins, the smaller one when two score alike. The work is one pass over the pixels and a short sum per candidate.
/// </remarks>
public static class TileSizeDetector
{
    /// <summary>The lowest score at which a grid counts as found.</summary>
    public const double MinContrast = 2.0;

    /// <summary>The tile size assumed when no grid is found: the tile of the classic texture pages.</summary>
    public const int ClassicTileSize = 64;

    // Two scores this close count as equal, and the smaller size wins.
    private const double Tie = 0.01;

    // Keeps a ratio finite over flat areas, in color levels.
    private const double Floor = 1.0;

    /// <summary>
    /// Estimates the tile size of a texture.
    /// </summary>
    /// <param name="image">The texture.</param>
    /// <returns>The estimate; never smaller than <see cref="TextureTileGrid.MinTileSize"/>.</returns>
    public static TileSizeEstimate Estimate(ImageC image)
    {
        int width = image.Width;
        int height = image.Height;
        int shorter = Math.Min(width, height);

        if (shorter < TextureTileGrid.MinTileSize)
            return new TileSizeEstimate(TextureTileGrid.MinTileSize, TileSizeSource.Assumed, 0.0);

        double[] columns = ColumnSteps(image);
        double[] rows = RowSteps(image);
        double total = Sum(columns) + Sum(rows);
        int positions = columns.Length + rows.Length;
        int bestSize = 0;
        double bestScore = 0.0;

        for (int size = TextureTileGrid.MinTileSize; size <= Math.Min(shorter, TextureTileGrid.MaxTileSize); size++)
        {
            if (Score(columns, rows, size, total, positions) is not { } score)
                continue;

            if (score > bestScore * (1.0 + Tie))
                (bestSize, bestScore) = (size, score);
        }

        if (bestScore >= MinContrast)
            return new TileSizeEstimate(bestSize, TileSizeSource.Detected, bestScore);

        if (width == height && width <= TextureTileGrid.MaxTileSize)
            return new TileSizeEstimate(width, TileSizeSource.WholeImage, bestScore);

        return new TileSizeEstimate(Math.Min(ClassicTileSize, shorter), TileSizeSource.Assumed, bestScore);
    }

    // The score of a size, or null when the size has no line with a whole tile on both sides.
    private static double? Score(double[] columns, double[] rows, int size, double total, int positions)
    {
        (double lineSum, int lineCount) = SumAt(columns, size, 0) + SumAt(rows, size, 0);

        if (lineCount == 0)
            return null;

        (double middleSum, int middleCount) = SumAt(columns, size, size / 2) + SumAt(rows, size, size / 2);
        double lines = lineSum / lineCount;
        double middles = middleCount == 0 ? 0.0 : middleSum / middleCount;
        double elsewhere = positions > lineCount ? (total - lineSum) / (positions - lineCount) : 0.0;

        return lines / (Math.Max(middles, elsewhere) + Floor);
    }

    // Sums the steps across the lines between two whole tiles (offset 0), or across the middle lines of the whole tiles (offset > 0). steps[i] is the change between
    // pixel i and pixel i + 1, so the line before pixel p is steps[p - 1].
    private static Total SumAt(double[] steps, int size, int offset)
    {
        int tiles = (steps.Length + 1) / size;
        int lines = offset == 0 ? tiles - 1 : tiles;
        var total = new Total(0.0, 0);

        for (int k = 0; k < lines; k++)
        {
            int pixel = offset == 0 ? (k + 1) * size : k * size + offset;

            total += new Total(steps[pixel - 1], 1);
        }

        return total;
    }

    private static double[] ColumnSteps(ImageC image)
    {
        var steps = new double[image.Width - 1];

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x + 1 < image.Width; x++)
                steps[x] += Step(image.GetPixel(x, y), image.GetPixel(x + 1, y));
        }

        Scale(steps, image.Height);

        return steps;
    }

    private static double[] RowSteps(ImageC image)
    {
        var steps = new double[image.Height - 1];

        for (int y = 0; y + 1 < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
                steps[y] += Step(image.GetPixel(x, y), image.GetPixel(x, y + 1));
        }

        Scale(steps, image.Width);

        return steps;
    }

    // The change between two pixels, with the change of transparency counted like a color.
    private static double Step(ColorC first, ColorC second)
        => EdgeStrip.Distance(first, second) + Math.Abs(first.A - second.A) / 3.0;

    private static void Scale(double[] steps, int count)
    {
        for (int i = 0; i < steps.Length; i++)
            steps[i] /= count;
    }

    private static double Sum(double[] values)
    {
        double sum = 0.0;

        foreach (double value in values)
            sum += value;

        return sum;
    }

    private readonly record struct Total(double Sum, int Count)
    {
        public static Total operator +(Total first, Total second)
            => new(first.Sum + second.Sum, first.Count + second.Count);
    }
}
