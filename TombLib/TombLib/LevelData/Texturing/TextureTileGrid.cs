#nullable enable

using System;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// The grid of square tiles that a texture image is cut into, numbered row by row from the top left: tile 0 is the top left tile, and the tiles of the first row come
/// before those of the second. A strip at the right or the bottom edge that is narrower than a tile belongs to no tile.
/// </summary>
public readonly record struct TextureTileGrid
{
    /// <summary>The smallest tile size, in pixels.</summary>
    public const int MinTileSize = 8;

    /// <summary>The largest tile size, in pixels.</summary>
    public const int MaxTileSize = 1024;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextureTileGrid"/> struct.
    /// </summary>
    /// <param name="imageWidth">The width of the image, in pixels.</param>
    /// <param name="imageHeight">The height of the image, in pixels.</param>
    /// <param name="tileSize">The edge of a tile, in pixels, from <see cref="MinTileSize"/> to <see cref="MaxTileSize"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is negative, or the tile size is outside its range.</exception>
    public TextureTileGrid(int imageWidth, int imageHeight, int tileSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(imageWidth);
        ArgumentOutOfRangeException.ThrowIfNegative(imageHeight);
        ArgumentOutOfRangeException.ThrowIfLessThan(tileSize, MinTileSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tileSize, MaxTileSize);

        ImageWidth = imageWidth;
        ImageHeight = imageHeight;
        TileSize = tileSize;
    }

    /// <summary>Gets the width of the image, in pixels.</summary>
    public int ImageWidth { get; }

    /// <summary>Gets the height of the image, in pixels.</summary>
    public int ImageHeight { get; }

    /// <summary>Gets the edge of a tile, in pixels.</summary>
    public int TileSize { get; }

    /// <summary>Gets the number of whole tiles in a row.</summary>
    public int Columns
        => ImageWidth / TileSize;

    /// <summary>Gets the number of whole tiles in a column.</summary>
    public int Rows
        => ImageHeight / TileSize;

    /// <summary>Gets the number of tiles.</summary>
    public int Count
        => Columns * Rows;

    /// <summary>
    /// Tells whether an index names a tile of the grid.
    /// </summary>
    /// <param name="index">The index.</param>
    /// <returns><see langword="true"/> when the tile exists.</returns>
    public bool Contains(int index)
        => index >= 0 && index < Count;

    /// <summary>
    /// Gets the index of the tile in a column and a row.
    /// </summary>
    /// <param name="column">The column, from 0 at the left.</param>
    /// <param name="row">The row, from 0 at the top.</param>
    /// <returns>The index.</returns>
    public int IndexOf(int column, int row)
        => row * Columns + column;

    /// <summary>
    /// Gets the pixels of a tile.
    /// </summary>
    /// <param name="index">The index of the tile.</param>
    /// <returns>The rectangle of the tile, in pixels: the left and top edges are inside, the right and bottom edges are the edges of the next tile.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The grid has no tile with that index.</exception>
    public RectangleInt2 GetPixels(int index)
    {
        if (!Contains(index))
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The grid has {Count} tiles.");

        int x = index % Columns * TileSize;
        int y = index / Columns * TileSize;

        return new RectangleInt2(x, y, x + TileSize, y + TileSize);
    }
}
