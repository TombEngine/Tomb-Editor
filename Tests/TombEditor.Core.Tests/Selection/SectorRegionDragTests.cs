using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering;

namespace TombEditor.Tests.Selection;

/// <summary>
/// The drags that change the selection piece by piece: Ctrl+Shift in the 3D view adds or takes out by the sector where it starts, Ctrl in the sector grid toggles a sector or adds a
/// rectangle, Ctrl+Shift there takes out. Each step starts again from the selection that the drag began with.
/// </summary>
[TestClass]
public sealed class SectorRegionDragTests
{
    private static readonly SectorSelection s_square = new() { Start = new VectorInt2(2, 2), End = new VectorInt2(5, 5), Arrow = ArrowType.EdgeN };

    [TestMethod]
    public void AClickInTheViewTogglesTheSector_AndKeepsTheArrow()
    {
        var inside = new VectorInt2(3, 3);
        SectorSelection without = SectorRegionDrag.BeginAddOrRemove(s_square, inside).SelectionAt(inside);

        Assert.IsFalse(without.Region.Contains(inside));
        Assert.AreEqual(15, without.Region.Count);
        Assert.AreEqual(ArrowType.EdgeN, without.Arrow);

        var outside = new VectorInt2(7, 1);
        SectorSelection with = SectorRegionDrag.BeginAddOrRemove(s_square, outside).SelectionAt(outside);

        Assert.IsTrue(with.Region.Contains(outside));
        Assert.AreEqual(17, with.Region.Count);
        Assert.AreEqual(new RectangleInt2(2, 1, 7, 5), with.Bounds);
    }

    [TestMethod]
    public void ADragInTheViewAddsWhenItStartsOutside_AndTakesOutWhenItStartsInside()
    {
        SectorRegion added = SectorRegionDrag.BeginAddOrRemove(s_square, new VectorInt2(6, 2)).RegionAt(new VectorInt2(7, 5));
        Assert.AreEqual(new SectorRegion(new RectangleInt2(2, 2, 7, 5)), added);

        // A drag that starts on a selected sector takes the rectangle out even where it crosses sectors that were not selected.
        SectorRegion cut = SectorRegionDrag.BeginAddOrRemove(s_square, new VectorInt2(4, 4)).RegionAt(new VectorInt2(8, 8));
        Assert.AreEqual(new SectorRegion(new RectangleInt2(2, 2, 5, 5)).Except(new RectangleInt2(4, 4, 5, 5)), cut);
    }

    [TestMethod]
    public void DraggingBackGivesTheSectorsBackTheirState()
    {
        var drag = SectorRegionDrag.BeginAddOrRemove(s_square, new VectorInt2(5, 5));

        Assert.AreEqual(8, drag.RegionAt(new VectorInt2(4, 2)).Count);
        Assert.AreEqual(15, drag.RegionAt(new VectorInt2(5, 5)).Count);
        Assert.AreEqual(s_square.Region.Without(new VectorInt2(5, 5)), drag.RegionAt(new VectorInt2(5, 5)));
    }

    [TestMethod]
    public void TakingOutTheLastSectorSelectsNothing()
    {
        var single = new SectorSelection { Start = new VectorInt2(3, 3), End = new VectorInt2(3, 3), Arrow = ArrowType.CornerNE };

        Assert.AreEqual(SectorSelection.None, SectorRegionDrag.BeginAddOrRemove(single, new VectorInt2(3, 3)).SelectionAt(new VectorInt2(3, 3)));
    }

    [TestMethod]
    public void NoSelectionCountsAsNoSector()
    {
        SectorSelection selection = SectorRegionDrag.BeginAddOrRemove(SectorSelection.None, new VectorInt2(4, 1)).SelectionAt(new VectorInt2(5, 2));

        Assert.AreEqual(new RectangleInt2(4, 1, 5, 2), selection.Bounds);
        Assert.IsTrue(selection.Region.IsWholeRectangle);
    }

    [TestMethod]
    public void ACtrlClickInTheGridTogglesTheSector_AndACtrlDragAddsTheRectangleOverIt()
    {
        var drag = SectorRegionDrag.Begin(s_square, new VectorInt2(5, 5), SectorRegionDragMode.ToggleThenAdd);

        Assert.IsFalse(drag.RegionAt(new VectorInt2(5, 5)).Contains(new VectorInt2(5, 5)));
        Assert.AreEqual(new SectorRegion(new RectangleInt2(2, 2, 6, 6)).Except(new RectangleInt2(2, 6, 4, 6)).Except(new RectangleInt2(6, 2, 6, 4)), drag.RegionAt(new VectorInt2(6, 6)));

        var outside = SectorRegionDrag.Begin(s_square, new VectorInt2(8, 8), SectorRegionDragMode.ToggleThenAdd);
        Assert.IsTrue(outside.RegionAt(new VectorInt2(8, 8)).Contains(new VectorInt2(8, 8)));
    }

    [TestMethod]
    public void ACtrlShiftDragInTheGridTakesOutEvenWhenItStartsOutside()
    {
        SectorRegion cut = SectorRegionDrag.Begin(s_square, new VectorInt2(0, 0), SectorRegionDragMode.Remove).RegionAt(new VectorInt2(3, 3));

        Assert.AreEqual(new SectorRegion(new RectangleInt2(2, 2, 5, 5)).Except(new RectangleInt2(2, 2, 3, 3)), cut);
    }
}
