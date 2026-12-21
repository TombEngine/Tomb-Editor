using TombEditor.Rendering;
using TombEditor.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// The arrow that each half of a split sector shows, on a step split at its north-west corner (the sloped half lies there, the flat half at the south-east) and on a diagonal wall
/// with the same split (only its flat half is open). A cross marks a half the keys leave alone, no picture a half that moves whole. An edge arrow never moves the open corner of a
/// diagonal wall: the split keeps it.
/// </summary>
[TestClass]
public sealed class SplitArrowPicturesTests
{
    [TestMethod]
    [DataRow(ArrowType.EntireFace, SectorTexture.None, SectorTexture.None, SectorTexture.None)]
    [DataRow(ArrowType.EdgeN, SectorTexture.cross, SectorTexture.cross, SectorTexture.cross)]
    [DataRow(ArrowType.EdgeE, SectorTexture.cross, SectorTexture.cross, SectorTexture.cross)]
    [DataRow(ArrowType.EdgeS, SectorTexture.cross, SectorTexture.cross, SectorTexture.cross)]
    [DataRow(ArrowType.EdgeW, SectorTexture.cross, SectorTexture.cross, SectorTexture.cross)]
    [DataRow(ArrowType.CornerNW, SectorTexture.cross, SectorTexture.arrow_nw, SectorTexture.cross)]
    [DataRow(ArrowType.CornerNE, SectorTexture.cross, SectorTexture.cross, SectorTexture.cross)]
    [DataRow(ArrowType.CornerSE, SectorTexture.cross, SectorTexture.cross, SectorTexture.None)]
    [DataRow(ArrowType.CornerSW, SectorTexture.cross, SectorTexture.cross, SectorTexture.cross)]
    public void EachHalfShowsWhatTheArrowMovesInIt(ArrowType arrow, SectorTexture stepFlat, SectorTexture stepSloped, SectorTexture wallFlat)
    {
        Assert.AreEqual(stepFlat, SplitArrowPictures.Get(arrow, DiagonalSplit.XnZp, SplitHalf.Flat, isWall: false));
        Assert.AreEqual(stepSloped, SplitArrowPictures.Get(arrow, DiagonalSplit.XnZp, SplitHalf.Sloped, isWall: false));
        Assert.AreEqual(wallFlat, SplitArrowPictures.Get(arrow, DiagonalSplit.XnZp, SplitHalf.Flat, isWall: true));
    }
}
