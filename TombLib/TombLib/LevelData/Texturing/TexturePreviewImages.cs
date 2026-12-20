#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// Cuts pictures of texture tiles out of a texture image, for a reader that looks at them instead of the file names: one area scaled up, or a contact sheet of the tiles of
/// a texture with their indexes. Pixels are sampled without smoothing, so small textures stay sharp, and transparent pixels are drawn over a checkerboard.
/// </summary>
public static class TexturePreviewImages
{
    /// <summary>The most columns of tiles on a contact sheet.</summary>
    public const int MaxSheetColumns = 8;

    /// <summary>The most rows of tiles on a contact sheet.</summary>
    public const int MaxSheetRows = 16;

    /// <summary>The most tiles on a contact sheet.</summary>
    public const int MaxSheetTiles = 64;

    /// <summary>The smallest edge of a picture, in pixels.</summary>
    public const int MinEdge = 16;

    /// <summary>The largest edge of a picture or of a cell of a contact sheet, in pixels.</summary>
    public const int MaxEdge = 512;

    private const int Gap = 2;
    private const int CheckerSize = 8;

    private static readonly ColorC s_background = new(32, 32, 32);
    private static readonly ColorC s_labelColor = new(255, 255, 255);
    private static readonly ColorC s_checkerLight = new(160, 160, 160);
    private static readonly ColorC s_checkerDark = new(112, 112, 112);

    /// <summary>
    /// Cuts an area of a texture image and scales it so that its longer edge has a given length.
    /// </summary>
    /// <param name="source">The texture image.</param>
    /// <param name="pixels">The area, in pixels of the image; it must lie inside the image and must not be empty.</param>
    /// <param name="longerEdge">The length of the longer edge of the picture, in pixels, from <see cref="MinEdge"/> to <see cref="MaxEdge"/>.</param>
    /// <returns>The picture.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The area is empty or not inside the image, or the edge is outside its range.</exception>
    public static ImageC Cut(ImageC source, RectangleInt2 pixels, int longerEdge)
    {
        CheckArea(source, pixels);
        ArgumentOutOfRangeException.ThrowIfLessThan(longerEdge, MinEdge);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(longerEdge, MaxEdge);

        int width = pixels.X1 - pixels.X0;
        int height = pixels.Y1 - pixels.Y0;
        int targetWidth = width >= height ? longerEdge : Math.Max(1, (int)Math.Round((double)longerEdge * width / height));
        int targetHeight = height >= width ? longerEdge : Math.Max(1, (int)Math.Round((double)longerEdge * height / width));

        ImageC result = ImageC.CreateNew(targetWidth, targetHeight);

        Draw(result, 0, 0, targetWidth, targetHeight, source, pixels);

        return result;
    }

    /// <summary>
    /// Gets the number of pages that the contact sheets of a texture fill.
    /// </summary>
    /// <param name="grid">The tiles of the texture.</param>
    /// <returns>The number of pages; 0 when the texture has no whole tile.</returns>
    public static int CountPages(TextureTileGrid grid)
    {
        if (grid.Count == 0)
            return 0;

        (int columns, int rows) = GetPageSize(grid);

        return DivideUp(grid.Columns, columns) * DivideUp(grid.Rows, rows);
    }

    /// <summary>
    /// Draws one page of the contact sheet of a texture. A page shows a block of the tiles in the layout they have in the texture (at most <see cref="MaxSheetColumns"/>
    /// columns, <see cref="MaxSheetRows"/> rows and <see cref="MaxSheetTiles"/> tiles), with the index of each tile written above it; the pages go through the blocks
    /// from left to right and then from top to bottom.
    /// </summary>
    /// <param name="source">The texture image.</param>
    /// <param name="grid">The tiles of the texture, which must fit the image.</param>
    /// <param name="page">The page, from 0.</param>
    /// <param name="cellSize">
    /// The edge of a tile on the sheet, in pixels, from <see cref="MinEdge"/> to <see cref="MaxEdge"/>. A cell is made wider than the tile when the index above it needs the room.
    /// </param>
    /// <returns>The sheet.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The page does not exist, the grid does not fit the image, or the cell size is outside its range.</exception>
    public static TextureSheet CreateSheet(ImageC source, TextureTileGrid grid, int page, int cellSize)
    {
        if (grid.ImageWidth > source.Width || grid.ImageHeight > source.Height)
            throw new ArgumentOutOfRangeException(nameof(grid), "The grid is larger than the image.");

        ArgumentOutOfRangeException.ThrowIfLessThan(cellSize, MinEdge);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cellSize, MaxEdge);

        int pageCount = CountPages(grid);

        if (page < 0 || page >= pageCount)
            throw new ArgumentOutOfRangeException(nameof(page), page, $"The texture has {pageCount} pages of tiles.");

        (int pageColumns, int pageRows) = GetPageSize(grid);
        int pagesAcross = DivideUp(grid.Columns, pageColumns);
        int firstColumn = page % pagesAcross * pageColumns;
        int firstRow = page / pagesAcross * pageRows;
        int columns = Math.Min(pageColumns, grid.Columns - firstColumn);
        int rows = Math.Min(pageRows, grid.Rows - firstRow);

        // The largest index of the page is the widest label: the font is drawn smaller, and the cells made wider, until it fits its cell, so labels never run into each other.
        int widestLabel = grid.IndexOf(firstColumn + columns - 1, firstRow + rows - 1);
        int scale = cellSize >= 48 && TileLabelFont.MeasureWidth(widestLabel, 2) + 2 * 2 <= cellSize ? 2 : 1;
        int cellWidth = Math.Max(cellSize, TileLabelFont.MeasureWidth(widestLabel, scale) + 2 * scale);
        int labelHeight = (TileLabelFont.DigitHeight + 2) * scale;
        int cellHeight = labelHeight + cellSize;

        ImageC image = ImageC.CreateNew(Gap + columns * (cellWidth + Gap), Gap + rows * (cellHeight + Gap));
        image.Fill(s_background);

        var tiles = new List<TextureSheetTile>(columns * rows);

        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int index = grid.IndexOf(firstColumn + column, firstRow + row);
                RectangleInt2 pixels = grid.GetPixels(index);
                int left = Gap + column * (cellWidth + Gap);
                int top = Gap + row * (cellHeight + Gap);

                TileLabelFont.Write(image, index, left + scale, top + scale, scale, s_labelColor);
                Draw(image, left, top + labelHeight, cellSize, cellSize, source, pixels);

                tiles.Add(new TextureSheetTile(index, column, row, pixels, IsBlank(source, pixels)));
            }
        }

        return new TextureSheet(image, page, pageCount, columns, rows, tiles);
    }

    /// <summary>
    /// Tells whether every pixel of an area has the same color, so the area shows nothing.
    /// </summary>
    /// <param name="source">The image.</param>
    /// <param name="pixels">The area, inside the image.</param>
    /// <returns><see langword="true"/> when the area has one color.</returns>
    public static bool IsBlank(ImageC source, RectangleInt2 pixels)
    {
        ColorC first = source.GetPixel(pixels.X0, pixels.Y0);

        for (int y = pixels.Y0; y < pixels.Y1; y++)
        {
            for (int x = pixels.X0; x < pixels.X1; x++)
            {
                if (source.GetPixel(x, y) != first)
                    return false;
            }
        }

        return true;
    }

    private static (int Columns, int Rows) GetPageSize(TextureTileGrid grid)
    {
        int columns = Math.Min(grid.Columns, MaxSheetColumns);
        int rows = Math.Min(grid.Rows, Math.Min(MaxSheetRows, MaxSheetTiles / Math.Max(1, columns)));

        return (columns, Math.Max(1, rows));
    }

    private static int DivideUp(int value, int divisor)
        => (value + divisor - 1) / divisor;

    private static void CheckArea(ImageC source, RectangleInt2 pixels)
    {
        if (pixels.X0 < 0 || pixels.Y0 < 0 || pixels.X1 > source.Width || pixels.Y1 > source.Height || pixels.X1 <= pixels.X0 || pixels.Y1 <= pixels.Y0)
            throw new ArgumentOutOfRangeException(nameof(pixels), $"The area {pixels} is empty or not inside the image of {source.Width} by {source.Height} pixels.");
    }

    // Samples the nearest source pixel for each target pixel and blends it over a checkerboard by its alpha.
    private static void Draw(ImageC target, int left, int top, int width, int height, ImageC source, RectangleInt2 pixels)
    {
        int sourceWidth = pixels.X1 - pixels.X0;
        int sourceHeight = pixels.Y1 - pixels.Y0;

        for (int y = 0; y < height; y++)
        {
            int sourceY = pixels.Y0 + (int)((long)y * sourceHeight / height);

            for (int x = 0; x < width; x++)
            {
                int sourceX = pixels.X0 + (int)((long)x * sourceWidth / width);
                ColorC color = source.GetPixel(sourceX, sourceY);
                ColorC checker = ((x / CheckerSize) + (y / CheckerSize)) % 2 == 0 ? s_checkerLight : s_checkerDark;

                target.SetPixel(left + x, top + y, Blend(checker, color));
            }
        }
    }

    private static ColorC Blend(ColorC background, ColorC color)
    {
        if (color.A == 255)
            return color;

        int alpha = color.A;

        return new ColorC(
            (byte)((color.R * alpha + background.R * (255 - alpha)) / 255),
            (byte)((color.G * alpha + background.G * (255 - alpha)) / 255),
            (byte)((color.B * alpha + background.B * (255 - alpha)) / 255));
    }
}
