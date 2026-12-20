#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// The tiles of a texture page and how their edges join: which tiles repeat seamlessly, and which tiles join each other, in which rotations and flips. Two edges join when the
/// color jump between them is no larger than the steps of the texture next to them (<see cref="EdgeJoin"/>).
/// </summary>
/// <remarks>
/// The edges of every tile and how each tile joins copies of itself are read when the analysis is made, which takes one pass over the pixels. The joins of a tile with the other
/// tiles are measured when they are first asked for and kept: each takes the edges of every other tile in all eight orientations, so asking for a few tiles of a large page stays
/// cheap. An edge pair whose mean colors are already too far apart to join is skipped without a pixel comparison.
/// </remarks>
public sealed class TextureTileAnalysis
{
    // The sides of a tile as the texture has them, each read left to right (top and bottom) or top to bottom (left and right).
    private enum Side
    {
        Top,
        Right,
        Bottom,
        Left
    }

    // Where the left and the top edge of a tile laid in each orientation come from: the side of the tile in the texture, and whether it is read backwards.
    private static readonly (Side Side, bool Reversed)[] s_placedLeft = [.. TileOrientation.All.Select(orientation => Locate(orientation, Side.Left))];
    private static readonly (Side Side, bool Reversed)[] s_placedTop = [.. TileOrientation.All.Select(orientation => Locate(orientation, Side.Top))];

    private static readonly TileNeighbor[] s_neighbors = [TileNeighbor.Right, TileNeighbor.Below];

    private readonly TileEdges?[] _edges;
    private readonly IReadOnlyList<TileJoin>?[] _joins;
    private readonly object _joinLock = new();

    /// <summary>
    /// Analyzes the tiles of a texture.
    /// </summary>
    /// <param name="image">The texture.</param>
    /// <param name="tileSize">The edge of a tile, in pixels, from <see cref="TextureTileGrid.MinTileSize"/> to <see cref="TextureTileGrid.MaxTileSize"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The tile size is outside its range.</exception>
    public TextureTileAnalysis(ImageC image, int tileSize)
    {
        Grid = new TextureTileGrid(image.Width, image.Height, tileSize);
        Image = image;
        _edges = new TileEdges?[Grid.Count];
        _joins = new IReadOnlyList<TileJoin>?[Grid.Count];

        var tiles = new TileProfile[Grid.Count];

        for (int index = 0; index < Grid.Count; index++)
        {
            RectangleInt2 pixels = Grid.GetPixels(index);
            bool blank = IsBlank(image, pixels);

            _edges[index] = blank ? null : TileEdges.Read(image, pixels);
            tiles[index] = Profile(index, pixels, blank);
        }

        Tiles = tiles;
    }

    /// <summary>Gets the texture that was analyzed.</summary>
    public ImageC Image { get; }

    /// <summary>Gets the tiles of the texture.</summary>
    public TextureTileGrid Grid { get; }

    /// <summary>Gets every tile, by its index.</summary>
    public IReadOnlyList<TileProfile> Tiles { get; }

    /// <summary>
    /// Gets the other tiles that join a tile seamlessly when they are laid to its right or below it, in the orientations in which they join, best first. Blank tiles are left out.
    /// </summary>
    /// <param name="tile">The index of the tile, laid as it is in the texture.</param>
    /// <returns>The joins; none for a blank tile.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The grid has no such tile.</exception>
    public IReadOnlyList<TileJoin> GetJoins(int tile)
    {
        if (!Grid.Contains(tile))
            throw new ArgumentOutOfRangeException(nameof(tile), tile, $"The grid has {Grid.Count} tiles.");

        lock (_joinLock)
            return _joins[tile] ??= FindJoins(tile);
    }

    /// <summary>
    /// Measures how a tile, laid as it is, joins another tile laid next to it in an orientation.
    /// </summary>
    /// <param name="first">The index of the first tile.</param>
    /// <param name="side">Where the second tile lies.</param>
    /// <param name="second">The index of the second tile; it may be the first one.</param>
    /// <param name="orientation">How the second tile is laid.</param>
    /// <returns>The join, or <see langword="null"/> when a tile is blank or the edges have too few opaque pixels to compare.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The grid has no such tile.</exception>
    public EdgeJoin? Compare(int first, TileNeighbor side, int second, TileOrientation orientation)
    {
        if (!Grid.Contains(first) || !Grid.Contains(second))
            throw new ArgumentOutOfRangeException(nameof(first), $"The grid has {Grid.Count} tiles; {first} and {second} were asked for.");

        if (_edges[first] is not { } a || _edges[second] is not { } b)
            return null;

        return Measure(a, side, b, orientation, prune: false);
    }

    private TileProfile Profile(int index, RectangleInt2 pixels, bool blank)
    {
        if (_edges[index] is not { } edges)
            return new TileProfile(index, pixels, blank, true, true, []);

        var joins = new List<TileJoin>();

        foreach (TileNeighbor side in s_neighbors)
        {
            Side ownSide = side == TileNeighbor.Right ? Side.Right : Side.Bottom;

            for (int i = 0; i < TileOrientation.All.Count; i++)
            {
                // The copy that shows the same pixels, in the same order, on the facing edge is a mirror image, which always joins.
                if ((side == TileNeighbor.Right ? s_placedLeft[i] : s_placedTop[i]) == (ownSide, false))
                    continue;

                if (Measure(edges, side, edges, TileOrientation.All[i], prune: false) is { Seamless: true } join)
                    joins.Add(new TileJoin(index, side, TileOrientation.All[i], join));
            }
        }

        bool across = joins.Any(static join => join.Side == TileNeighbor.Right && join.Orientation.IsIdentity);
        bool down = joins.Any(static join => join.Side == TileNeighbor.Below && join.Orientation.IsIdentity);

        return new TileProfile(index, pixels, blank, across, down, Rank(joins));
    }

    private IReadOnlyList<TileJoin> FindJoins(int tile)
    {
        if (_edges[tile] is not { } edges)
            return [];

        var joins = new List<TileJoin>();

        for (int other = 0; other < Grid.Count; other++)
        {
            if (other == tile || _edges[other] is not { } otherEdges)
                continue;

            foreach (TileNeighbor side in s_neighbors)
            {
                foreach (TileOrientation orientation in TileOrientation.All)
                {
                    if (Measure(edges, side, otherEdges, orientation, prune: true) is { Seamless: true } join)
                        joins.Add(new TileJoin(other, side, orientation, join));
                }
            }
        }

        return Rank(joins);
    }

    private static EdgeJoin? Measure(TileEdges first, TileNeighbor side, TileEdges second, TileOrientation orientation, bool prune)
    {
        int index = (orientation.QuarterTurns & 3) + (orientation.Mirror ? 4 : 0);
        EdgeSummary own = side == TileNeighbor.Right ? first.Get(Side.Right) : first.Get(Side.Bottom);
        (Side otherSide, bool reversed) = side == TileNeighbor.Right ? s_placedLeft[index] : s_placedTop[index];
        EdgeSummary other = second.Get(otherSide);

        // The mean difference of two strips is never below the difference of their means, so a pair that is too far apart on average cannot join.
        if (prune && own.Opaque && other.Opaque && EdgeSummary.MeanDistance(own, other) > new EdgeJoin(0.0, (own.Typical + other.Typical) * 0.5).Limit)
            return null;

        return own.Strip.Join(other.Strip, reversed);
    }

    private static IReadOnlyList<TileJoin> Rank(List<TileJoin> joins)
        => [.. joins.OrderBy(static join => join.Join.Difference / join.Join.Limit).ThenBy(static join => join.Tile).ThenBy(static join => join.Side)];

    private static bool IsBlank(ImageC image, RectangleInt2 pixels)
    {
        if (TexturePreviewImages.IsBlank(image, pixels))
            return true;

        for (int y = pixels.Y0; y < pixels.Y1; y++)
        {
            for (int x = pixels.X0; x < pixels.X1; x++)
            {
                if (EdgeStrip.IsOpaque(image.GetPixel(x, y)))
                    return false;
            }
        }

        return true;
    }

    // Finds the side of the tile in the texture that becomes a side of the laid tile, and whether it is read backwards there.
    private static (Side Side, bool Reversed) Locate(TileOrientation orientation, Side placed)
    {
        const int Size = 4;

        (int X, int Y) first = orientation.ToSource(PixelOf(placed, 0, Size).X, PixelOf(placed, 0, Size).Y, Size);
        (int X, int Y) second = orientation.ToSource(PixelOf(placed, 1, Size).X, PixelOf(placed, 1, Size).Y, Size);

        // The second pixel is not a corner, so it lies on one side only.
        foreach (Side side in Enum.GetValues<Side>())
        {
            for (int i = 0; i < Size; i++)
            {
                if (PixelOf(side, i, Size) == second)
                    return (side, PixelOf(side, i - 1, Size) != first);
            }
        }

        throw new InvalidOperationException("An orientation maps the edge of a tile onto its inside.");
    }

    // The pixel at a position along a side, in the order in which the side is read.
    private static (int X, int Y) PixelOf(Side side, int position, int size) => side switch
    {
        Side.Top => (position, 0),
        Side.Right => (size - 1, position),
        Side.Bottom => (position, size - 1),
        _ => (0, position)
    };

    // The four sides of a tile, each with its strip and the summary that rules out pairs quickly.
    private sealed class TileEdges(EdgeSummary[] sides)
    {
        public EdgeSummary Get(Side side)
            => sides[(int)side];

        public static TileEdges Read(ImageC image, RectangleInt2 pixels)
        {
            int size = pixels.X1 - pixels.X0;

            return new TileEdges([.. Enum.GetValues<Side>().Select(side => EdgeSummary.Of(ReadSide(image, pixels, side, size)))]);
        }

        private static EdgeStrip ReadSide(ImageC image, RectangleInt2 pixels, Side side, int size)
        {
            var edge = new ColorC[size];
            var inner = new ColorC[size];
            (int stepX, int stepY) = side switch
            {
                Side.Top => (0, 1),
                Side.Right => (-1, 0),
                Side.Bottom => (0, -1),
                _ => (1, 0)
            };

            for (int i = 0; i < size; i++)
            {
                (int x, int y) = PixelOf(side, i, size);

                edge[i] = image.GetPixel(pixels.X0 + x, pixels.Y0 + y);
                inner[i] = image.GetPixel(pixels.X0 + x + stepX, pixels.Y0 + y + stepY);
            }

            return new EdgeStrip(edge, inner);
        }
    }

    // A strip with its mean color, its typical step and whether it is opaque throughout.
    private sealed record EdgeSummary(EdgeStrip Strip, double Red, double Green, double Blue, double Typical, bool Opaque)
    {
        public static EdgeSummary Of(EdgeStrip strip)
        {
            double red = 0.0;
            double green = 0.0;
            double blue = 0.0;
            double typical = 0.0;

            for (int i = 0; i < strip.Length; i++)
            {
                red += strip.Edge[i].R;
                green += strip.Edge[i].G;
                blue += strip.Edge[i].B;
                typical += EdgeStrip.Distance(strip.Edge[i], strip.Inner[i]);
            }

            int count = Math.Max(1, strip.Length);

            return new EdgeSummary(strip, red / count, green / count, blue / count, typical / count, strip.IsOpaque());
        }

        public static double MeanDistance(EdgeSummary first, EdgeSummary second)
            => (Math.Abs(first.Red - second.Red) + Math.Abs(first.Green - second.Green) + Math.Abs(first.Blue - second.Blue)) / 3.0;
    }
}
