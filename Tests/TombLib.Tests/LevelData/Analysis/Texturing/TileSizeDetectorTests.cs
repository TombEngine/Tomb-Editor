using TestSupport;
using TombLib.LevelData.Analysis.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Analysis.Texturing;

/// <summary>
/// The tile size that the texture analysis finds in a page: the size of its tiles, not a multiple or a fraction of it, odd sizes too, and no grid in a picture that has none.
/// </summary>
[TestClass]
public class TileSizeDetectorTests
{
    [TestMethod]
    [DataRow(256, 256, 64)]
    [DataRow(256, 256, 128)]
    [DataRow(192, 192, 48)]
    [DataRow(512, 256, 32)]
    public void APageOfTilesGivesTheSizeOfItsTiles_NotAMultipleOrAFractionOfIt(int width, int height, int tileSize)
    {
        TileSizeEstimate estimate = TileSizeDetector.Estimate(TexturePictures.ColoredTiles(width, height, tileSize));

        Assert.AreEqual(tileSize, estimate.TileSize);
        Assert.AreEqual(TileSizeSource.Detected, estimate.Source);
        Assert.IsTrue(estimate.Contrast >= TileSizeDetector.MinContrast, $"The contrast was {estimate.Contrast}.");
    }

    [TestMethod]
    public void APictureWithoutAGridIsOneTileWhenItIsSquare_AndClassicTilesOtherwise()
    {
        ImageC square = TexturePictures.Patterned(128, 128, 128);
        ImageC wide = TexturePictures.Patterned(256, 128, 256);

        TileSizeEstimate squareEstimate = TileSizeDetector.Estimate(square);
        TileSizeEstimate wideEstimate = TileSizeDetector.Estimate(wide);

        Assert.AreEqual((128, TileSizeSource.WholeImage), (squareEstimate.TileSize, squareEstimate.Source));
        Assert.AreEqual((TileSizeDetector.ClassicTileSize, TileSizeSource.Assumed), (wideEstimate.TileSize, wideEstimate.Source));
    }
}
