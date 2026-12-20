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
        var join = new JoinSum();

        for (int i = 0; i < count; i++)
        {
            int j = reverseOther ? other.Length - 1 - i : i;

            join.Add(Edge[i], Inner[i], other.Edge[j], other.Inner[j]);
        }

        return join.ToJoin(count);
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

    /// <summary>
    /// Sums the pixel pairs of two edges that face each other, so a join can be measured while the pixels are read and given up as soon as its jump is sure to be too large.
    /// </summary>
    internal struct JoinSum
    {
        private double _difference;
        private double _typical;
        private int _compared;

        /// <summary>
        /// Adds a pair of facing pixels with the pixels one step inside them; a pair with a pixel that is not opaque enough is left out.
        /// </summary>
        /// <param name="edge">The edge pixel of the first picture.</param>
        /// <param name="inner">The pixel one step inside it.</param>
        /// <param name="otherEdge">The edge pixel of the second picture that faces it.</param>
        /// <param name="otherInner">The pixel one step inside that one.</param>
        public void Add(ColorC edge, ColorC inner, ColorC otherEdge, ColorC otherInner)
        {
            if (edge.A < OpaqueAlpha || inner.A < OpaqueAlpha || otherEdge.A < OpaqueAlpha || otherInner.A < OpaqueAlpha)
                return;

            _difference += Distance(edge, otherEdge);
            _typical += (Distance(edge, inner) + Distance(otherEdge, otherInner)) * 0.5;
            _compared++;
        }

        /// <summary>
        /// Tells whether the mean jump of the whole edge is sure to be above a value whatever pixels follow: the sum so far is larger than the value for every pair of the edge.
        /// </summary>
        /// <param name="difference">The mean jump, from 0 to 255.</param>
        /// <param name="count">The pairs of the whole edge.</param>
        /// <returns><see langword="true"/> when the mean jump will be above the value.</returns>
        public readonly bool IsSurelyAbove(double difference, int count)
            => _difference > difference * count;

        /// <summary>
        /// Gets the join of the pairs added.
        /// </summary>
        /// <param name="count">The pairs of the whole edge, those left out included.</param>
        /// <returns>The join, or <see langword="null"/> when fewer than half of the pairs were opaque on both sides.</returns>
        public readonly EdgeJoin? ToJoin(int count)
        {
            if (_compared == 0 || _compared * 2 < count)
                return null;

            return new EdgeJoin(_difference / _compared, _typical / _compared);
        }
    }
}
