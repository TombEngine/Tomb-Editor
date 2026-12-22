using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Texturing;

/// <summary>
/// The pictures that an agent reads texture tiles from: the tile numbering that the contact sheet writes must be the numbering that the texturing commands take, the
/// pages must cover every tile once, and a picture must show the pixels of the area it names.
/// </summary>
[TestClass]
public class TexturePreviewImagesTests
{
    [TestMethod]
    public void TilesAreNumberedRowByRowFromTheTopLeft_AndAPartialStripHasNoTile()
    {
        var grid = new TextureTileGrid(256 + 40, 128, 64);

        Assert.AreEqual((4, 2, 8), (grid.Columns, grid.Rows, grid.Count));
        Assert.AreEqual(new RectangleInt2(0, 0, 64, 64), grid.GetPixels(0));
        Assert.AreEqual(new RectangleInt2(192, 0, 256, 64), grid.GetPixels(3));
        Assert.AreEqual(new RectangleInt2(64, 64, 128, 128), grid.GetPixels(5));
        Assert.IsFalse(grid.Contains(8));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => grid.GetPixels(8));
    }

    [TestMethod]
    public void EachCellOfASheetShowsTheTileWhoseIndexItListsAndTheGridNames()
    {
        // Every tile of the texture has its own color, so the color in a cell tells which tile the cell shows.
        var grid = new TextureTileGrid(256, 256, 64);
        ImageC texture = ColoredTiles(grid);

        TextureSheet sheet = TexturePreviewImages.CreateSheet(texture, grid, 0, 64);

        Assert.AreEqual(16, sheet.Tiles.Count);
        Assert.AreEqual((4, 4, 1), (sheet.Columns, sheet.Rows, sheet.PageCount));

        foreach (TextureSheetTile tile in sheet.Tiles)
        {
            Assert.AreEqual(grid.GetPixels(tile.Index), tile.Pixels);
            Assert.AreEqual(grid.IndexOf(tile.Column, tile.Row), tile.Index, "The first page shows the tiles in the layout they have in the texture.");
            Assert.AreEqual(ColorOf(tile.Index), CellCenter(sheet, tile), "The cell of tile " + tile.Index + " shows another tile.");
        }
    }

    [TestMethod]
    public void ThePagesOfAWideTextureCoverEveryTileOnce_AndNoPageHoldsMoreThanTheCap()
    {
        var grid = new TextureTileGrid(1024, 512, 32);
        ImageC texture = ColoredTiles(grid);
        int pageCount = TexturePreviewImages.CountPages(grid);
        var seen = new List<int>();

        for (int page = 0; page < pageCount; page++)
        {
            TextureSheet sheet = TexturePreviewImages.CreateSheet(texture, grid, page, 16);

            Assert.IsTrue(sheet.Tiles.Count <= TexturePreviewImages.MaxSheetTiles);
            Assert.IsTrue(sheet.Columns <= TexturePreviewImages.MaxSheetColumns && sheet.Rows <= TexturePreviewImages.MaxSheetRows);
            seen.AddRange(sheet.Tiles.Select(static tile => tile.Index));
        }

        CollectionAssert.AreEquivalent(Enumerable.Range(0, grid.Count).ToList(), seen);
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => TexturePreviewImages.CreateSheet(texture, grid, pageCount, 16));
    }

    [TestMethod]
    public void LongIndexesOnSmallCellsStayApart_SoEveryLabelOfARowCanBeRead()
    {
        // Tiles of 8 pixels on a 1024 by 1024 texture number up to 16383: the last page has five-digit labels, wider than a cell of 16 pixels.
        var grid = new TextureTileGrid(1024, 1024, 8);
        ImageC texture = ColoredTiles(grid);
        TextureSheet sheet = TexturePreviewImages.CreateSheet(texture, grid, TexturePreviewImages.CountPages(grid) - 1, 16);
        ColorC background = sheet.Image.GetPixel(0, 0);

        // A column of the label strip of the first row (7 pixels high below the 2 pixel border) is written when any of its pixels is not the background; the labels are
        // the runs of written columns that are apart by more than the one pixel between two digits.
        int labels = 0;
        int? lastWritten = null;

        for (int x = 0; x < sheet.Image.Width; x++)
        {
            if (!Enumerable.Range(2, 7).Any(y => sheet.Image.GetPixel(x, y) != background))
                continue;

            if (lastWritten is null || x - lastWritten > 2)
                labels++;

            lastWritten = x;
        }

        Assert.IsTrue(sheet.Tiles[0].Index >= 10000, "The page shows five-digit indexes.");
        Assert.AreEqual(sheet.Columns, labels, "Each cell of the row has its own label, apart from its neighbors.");
    }

    [TestMethod]
    public void ATileOfOneColorIsBlank_AndATileWithAnotherPixelIsNot()
    {
        var grid = new TextureTileGrid(128, 64, 64);
        ImageC texture = ImageC.CreateNew(128, 64);

        texture.SetPixel(100, 10, new ColorC(255, 0, 0));

        TextureSheet sheet = TexturePreviewImages.CreateSheet(texture, grid, 0, 32);

        Assert.IsTrue(sheet.Tiles[0].Blank);
        Assert.IsFalse(sheet.Tiles[1].Blank);
    }

    [TestMethod]
    public void ACutKeepsTheShapeOfTheArea_AndEnlargesEveryPixelWithoutSmoothing()
    {
        ImageC texture = ImageC.CreateNew(64, 64);

        texture.Fill(new ColorC(0, 0, 255));
        texture.SetPixel(8, 4, new ColorC(255, 0, 0));

        ImageC picture = TexturePreviewImages.Cut(texture, new RectangleInt2(8, 4, 16, 8), 64);

        Assert.AreEqual((64, 32), (picture.Width, picture.Height));
        Assert.AreEqual(new ColorC(255, 0, 0), picture.GetPixel(7, 7), "The first source pixel fills an 8 by 8 block.");
        Assert.AreEqual(new ColorC(0, 0, 255), picture.GetPixel(8, 7));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => TexturePreviewImages.Cut(texture, new RectangleInt2(60, 0, 70, 8), 64));
    }

    [TestMethod]
    public void ATransparentPixelShowsTheCheckerboard_AndAnOpaqueOneItsOwnColor()
    {
        ImageC texture = ImageC.CreateNew(2, 1);

        texture.SetPixel(0, 0, new ColorC(10, 20, 30, 0));
        texture.SetPixel(1, 0, new ColorC(10, 20, 30));

        ImageC picture = TexturePreviewImages.Cut(texture, new RectangleInt2(0, 0, 2, 1), 32);

        Assert.AreEqual(255, picture.GetPixel(0, 0).A);
        Assert.AreNotEqual(new ColorC(10, 20, 30), picture.GetPixel(0, 0));
        Assert.AreEqual(new ColorC(10, 20, 30), picture.GetPixel(31, 0));
    }

    private static ImageC ColoredTiles(TextureTileGrid grid)
    {
        ImageC image = ImageC.CreateNew(grid.ImageWidth, grid.ImageHeight);

        for (int index = 0; index < grid.Count; index++)
        {
            RectangleInt2 pixels = grid.GetPixels(index);

            for (int y = pixels.Y0; y < pixels.Y1; y++)
            {
                for (int x = pixels.X0; x < pixels.X1; x++)
                    image.SetPixel(x, y, ColorOf(index));
            }
        }

        return image;
    }

    private static ColorC ColorOf(int index)
        => new((byte)(index * 7 % 256), (byte)(index / 3 * 11 % 256), (byte)(200 - index % 50));

    // The center of the picture of a tile: below the label strip, in the middle of the cell.
    private static ColorC CellCenter(TextureSheet sheet, TextureSheetTile tile)
    {
        int cellWidth = (sheet.Image.Width - 2) / sheet.Columns;
        int cellHeight = (sheet.Image.Height - 2) / sheet.Rows;
        int x = 2 + tile.Column * cellWidth + cellWidth / 2;
        int y = 2 + tile.Row * cellHeight + cellHeight - cellWidth / 2;

        return sheet.Image.GetPixel(x, y);
    }
}
