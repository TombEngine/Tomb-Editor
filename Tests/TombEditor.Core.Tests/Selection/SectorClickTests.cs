using System.Numerics;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Selection;

/// <summary>
/// A press of the 3D view on a sector: a click selects the part that it picked, a half of a split sector; a drag, which leaves the sector or moves more than a few pixels, selects whole
/// sectors from then on.
/// </summary>
[TestClass]
public sealed class SectorClickTests
{
    private static readonly VectorInt2 s_sector = new(3, 4);
    private static readonly SectorPart s_half = SectorPart.Half(SectorEdge.XpZp, SectorVerticalPart.QA);

    [TestMethod]
    public void AClickSelectsThePickedHalf_AndASmallMoveInsideTheSectorIsStillAClick()
    {
        SectorClick click = SectorClick.Begin(new Vector2(100, 100), s_sector, s_half).MovedTo(new Vector2(105, 104), s_sector);

        Assert.IsFalse(click.Dragged);
        Assert.AreEqual(s_half, click.Selection().Region.PartAt(s_sector));
        Assert.AreEqual(new RectangleInt2(s_sector, s_sector), click.Selection().Bounds);
    }

    [TestMethod]
    public void APressThatMovesFarOrLeavesTheSectorSelectsTheWholeSector_AndStaysADrag()
    {
        SectorClick far = SectorClick.Begin(new Vector2(100, 100), s_sector, s_half).MovedTo(new Vector2(109, 100), s_sector);
        Assert.IsTrue(far.Dragged);
        Assert.AreEqual(new SectorSelection { Start = s_sector, End = s_sector }, far.Selection());

        SectorClick back = SectorClick.Begin(new Vector2(100, 100), s_sector, s_half)
            .MovedTo(new Vector2(101, 100), new VectorInt2(4, 4))
            .MovedTo(new Vector2(100, 100), s_sector);
        Assert.IsTrue(back.Dragged, "Coming back to the sector keeps the drag.");
        Assert.AreEqual(SectorPart.Whole, back.Part);
    }

    [TestMethod]
    public void AClickOnASectorPickedWholeSelectsThePlainSector()
        => Assert.AreEqual(new SectorSelection { Start = s_sector, End = s_sector }, SectorClick.Begin(Vector2.Zero, s_sector, SectorPart.Whole).Selection());
}
