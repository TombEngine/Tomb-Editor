#nullable enable

using System;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// The pixels along an edge of a picture and the pixels one step inside them, in the same order, so the edges of two pictures can be compared where they meet.
/// </summary>
/// <param name="Edge">The pixels on the edge.</param>
/// <param name="Inner">The pixels one step inside, each next to the edge pixel of the same index.</param>
internal readonly record struct EdgeStrip(ColorC[] Edge, ColorC[] Inner)
{
    // A pixel more transparent than this is left out of a comparison: an alpha-tested texture does not draw it.
    private const int OpaqueAlpha = 128;

    /// <summary>Gets the number of pixels along the edge.</summary>
    public int Length
        => Edge.Length;

    /// <summary>
    /// Measures how well this edge joins another one that faces it pixel by pixel.
    /// </summary>
    /// <param name="other">The other edge, of the same length.</param>
    /// <param name="reverseOther">Whether the other edge faces this one from its last pixel to its first.</param>
    /// <returns>The join, or <see langword="null"/> when fewer than half of the pixel pairs are opaque on both sides, so there is nothing drawn to compare.</returns>
    public EdgeJoin? Join(EdgeStrip other, bool reverseOther = false)
    {
        int count = Math.Min(Length, other.Length);
        double difference = 0.0;
        double typical = 0.0;
        int compared = 0;

        for (int i = 0; i < count; i++)
        {
            int j = reverseOther ? other.Length - 1 - i : i;

            if (Edge[i].A < OpaqueAlpha || Inner[i].A < OpaqueAlpha || other.Edge[j].A < OpaqueAlpha || other.Inner[j].A < OpaqueAlpha)
                continue;

            difference += Distance(Edge[i], other.Edge[j]);
            typical += (Distance(Edge[i], Inner[i]) + Distance(other.Edge[j], other.Inner[j])) * 0.5;
            compared++;
        }

        if (compared == 0 || compared * 2 < count)
            return null;

        return new EdgeJoin(difference / compared, typical / compared);
    }

    /// <summary>
    /// Gets whether every pixel of the strip is opaque enough to be compared.
    /// </summary>
    /// <returns><see langword="true"/> when no pixel is left out of a comparison.</returns>
    public bool IsOpaque()
    {
        for (int i = 0; i < Length; i++)
        {
            if (Edge[i].A < OpaqueAlpha || Inner[i].A < OpaqueAlpha)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Tells whether a pixel is opaque enough to be drawn by an alpha-tested texture.
    /// </summary>
    /// <param name="color">The pixel.</param>
    /// <returns><see langword="true"/> when the pixel is drawn.</returns>
    public static bool IsOpaque(ColorC color)
        => color.A >= OpaqueAlpha;

    /// <summary>
    /// Gets the color difference of two pixels: the mean of the differences of red, green and blue.
    /// </summary>
    /// <param name="first">The first pixel.</param>
    /// <param name="second">The second pixel.</param>
    /// <returns>The difference, from 0 to 255.</returns>
    public static double Distance(ColorC first, ColorC second)
        => (Math.Abs(first.R - second.R) + Math.Abs(first.G - second.G) + Math.Abs(first.B - second.B)) / 3.0;
}
