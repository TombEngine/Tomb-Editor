using TestSupport;
using TombLib.LevelData.Analysis.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Analysis.Texturing;

/// <summary>
/// The edge analysis of the tiles of a page: which tiles repeat seamlessly, which join a copy of themselves only when it is turned, which tiles join other tiles and in which
/// orientation, and the cache that keeps an analysis until the picture of the texture changes.
/// </summary>
[TestClass]
public class TextureTileAnalysisTests
{
    private const int Size = 64;

    [TestMethod]
    public void ATileOfAPatternThatRepeatsJoinsItselfAcrossAndDown_AndARampOnlyDownOrWithACopyTurnedHalfAround()
    {
        // Tile 0 repeats its pattern every 64 pixels; tile 1 brightens from left to right and is the same in every row.
        ImageC page = ImageC.CreateNew(2 * Size, Size);

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                byte gray = TexturePictures.Pattern(x, y, Size);

                page.SetPixel(x, y, gray, gray, (byte)(255 - gray));
                page.SetPixel(Size + x, y, (byte)(x * 4), (byte)(x * 4), (byte)(x * 4));
            }
        }

        var analysis = new TextureTileAnalysis(page, Size);
        TileProfile pattern = analysis.Tiles[0];
        TileProfile ramp = analysis.Tiles[1];

        Assert.IsTrue(pattern.RepeatsAcross && pattern.RepeatsDown);
        Assert.IsFalse(ramp.RepeatsAcross, "The bright right edge meets the dark left edge of the copy.");
        Assert.IsTrue(ramp.RepeatsDown);
        Assert.IsTrue(ramp.SelfJoins.Any(static join => join.Side == TileNeighbor.Right && join.Orientation == new TileOrientation(2, false)), "A copy turned half around puts its bright edge next to the bright edge.");
        Assert.IsFalse(ramp.SelfJoins.Any(static join => join.Side == TileNeighbor.Right && join.Orientation == new TileOrientation(0, true)), "The mirror image always joins, so it is not listed.");
    }

    [TestMethod]
    public void ATileJoinsTheTileThatContinuesItsPicture_AlsoWhenThatTileIsStoredTurned_AndBlankTilesAreLeftOut()
    {
        // A pattern of 128 pixels is cut into a left half (tile 0) and a right half (tile 1); tile 2 is the right half turned a quarter clockwise, tile 3 is blank.
        ImageC wide = TexturePictures.Patterned(2 * Size, Size, 2 * Size);
        ImageC page = ImageC.CreateNew(4 * Size, Size);

        TexturePictures.CopyTurned(wide, 0, 0, page, 0, 0, Size, 0);
        TexturePictures.CopyTurned(wide, Size, 0, page, Size, 0, Size, 0);
        TexturePictures.CopyTurned(wide, Size, 0, page, 2 * Size, 0, Size, 1);

        var analysis = new TextureTileAnalysis(page, Size);
        IReadOnlyList<TileJoin> joins = analysis.GetJoins(0);

        Assert.IsTrue(analysis.Tiles[3].Blank);
        Assert.IsTrue(joins.Any(static join => join.Tile == 1 && join.Side == TileNeighbor.Right && join.Orientation.IsIdentity));
        Assert.IsTrue(joins.Any(static join => join.Tile == 2 && join.Side == TileNeighbor.Right && join.Orientation == new TileOrientation(3, false)), "Three more quarter turns bring tile 2 back upright.");
        Assert.IsFalse(joins.Any(static join => join.Tile == 3), "A blank tile joins every tile of its color, so it is never listed.");
        Assert.IsFalse(analysis.Compare(0, TileNeighbor.Right, 1, new TileOrientation(1, false))!.Value.Seamless);
    }

    [TestMethod]
    public void TheCacheKeepsTheAnalysisOfATexture_UntilTheTextureGetsANewPicture()
    {
        var texture = new TexturePictures.Picture(TexturePictures.ColoredTiles(128, 128, 64));
        var cache = new TileAnalysisCache();

        TextureTileAnalysis first = cache.Get(texture, 64);

        Assert.AreSame(first, cache.Get(texture, 64));
        Assert.AreEqual(64, cache.EstimateTileSize(texture).TileSize);

        texture.Replace(TexturePictures.ColoredTiles(128, 128, 32));

        Assert.AreNotSame(first, cache.Get(texture, 64));
        Assert.AreEqual(32, cache.EstimateTileSize(texture).TileSize);
    }
}
