using TombEditor.Rendering;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// The arrow that each half of a split sector shows, on a split at its north-west corner: the main half has the north-west corner, the step half the south-east one, and both have
/// the diagonal corners north-east and south-west. A cross marks a half that the arrow leaves alone, no picture a half that moves whole, and the diagonal edge of a half shows the
/// arrow from its own corner across the diagonal.
/// </summary>
[TestClass]
public sealed class SplitArrowPicturesTests
{
    [TestMethod]
    [DataRow(ArrowType.EntireFace, SectorTexture.None, SectorTexture.None)]
    [DataRow(ArrowType.EdgeN, SectorTexture.arrow_up, SectorTexture.arrow_ne)]
    [DataRow(ArrowType.EdgeE, SectorTexture.arrow_ne, SectorTexture.arrow_right)]
    [DataRow(ArrowType.EdgeS, SectorTexture.arrow_sw, SectorTexture.arrow_down)]
    [DataRow(ArrowType.EdgeW, SectorTexture.arrow_left, SectorTexture.arrow_sw)]
    [DataRow(ArrowType.CornerNW, SectorTexture.arrow_nw, SectorTexture.cross)]
    [DataRow(ArrowType.CornerNE, SectorTexture.arrow_ne, SectorTexture.arrow_ne)]
    [DataRow(ArrowType.CornerSE, SectorTexture.cross, SectorTexture.arrow_se)]
    [DataRow(ArrowType.CornerSW, SectorTexture.arrow_sw, SectorTexture.arrow_sw)]
    [DataRow(ArrowType.DiagonalNWSE, SectorTexture.arrow_nw, SectorTexture.arrow_se)]
    [DataRow(ArrowType.DiagonalNESW, SectorTexture.arrow_se, SectorTexture.arrow_nw)]
    public void EachHalfShowsWhatTheArrowMovesInIt(ArrowType arrow, SectorTexture main, SectorTexture step)
    {
        Assert.AreEqual(main, SplitArrowPictures.Get(arrow, DiagonalSplit.XnZp, SurfaceHalf.Main));
        Assert.AreEqual(step, SplitArrowPictures.Get(arrow, DiagonalSplit.XnZp, SurfaceHalf.Step));
    }
}
