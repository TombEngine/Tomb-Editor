using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The corners that a smooth edit of a region moves around it: every corner of a sector outside the region that touches a sector of the region, and no other.
/// </summary>
[TestClass]
public sealed class SectorRegionRingTests
{
    [TestMethod]
    public void TheRingOfARectangleIsItsSidesAndItsCorners()
    {
        var ring = SectorRegionRing.CornersAround(new SectorRegion(new RectangleInt2(2, 2, 3, 3)));

        // Two sides of two sectors each give two corners per sector, and the four diagonal neighbours give one corner each.
        Assert.AreEqual(4 * 2 * 2 + 4, ring.Count);
        CollectionAssert.Contains(ring.ToList(), new SectorCorner(new VectorInt2(1, 1), SectorEdge.XpZp));
        CollectionAssert.Contains(ring.ToList(), new SectorCorner(new VectorInt2(2, 4), SectorEdge.XnZn));
        CollectionAssert.Contains(ring.ToList(), new SectorCorner(new VectorInt2(2, 4), SectorEdge.XpZn));
        CollectionAssert.DoesNotContain(ring.ToList(), new SectorCorner(new VectorInt2(2, 4), SectorEdge.XnZp));
        Assert.IsTrue(ring.All(corner => !new RectangleInt2(2, 2, 3, 3).Contains(corner.Sector)));
    }

    [TestMethod]
    public void AHoleMovesAllFourCornersOfTheSectorInIt()
    {
        SectorRegion square = new SectorRegion(new RectangleInt2(1, 1, 3, 3)).Without(new VectorInt2(2, 2));
        var hole = SectorRegionRing.CornersAround(square).Where(corner => corner.Sector == new VectorInt2(2, 2)).Select(corner => corner.Corner).ToList();

        CollectionAssert.AreEquivalent(new[] { SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn }, hole);
    }

    [TestMethod]
    public void ACheckerboardListsEachCornerOnce_InOrder()
    {
        SectorRegion board = new SectorRegion(new RectangleInt2(0, 0, 0, 0)).With(new VectorInt2(1, 1)).With(new VectorInt2(2, 0));
        var ring = SectorRegionRing.CornersAround(board);

        Assert.AreEqual(ring.Count, ring.Distinct().Count());

        // The sector between three selected ones on a diagonal shares a corner with each of them.
        var between = ring.Where(corner => corner.Sector == new VectorInt2(1, 0)).Select(corner => corner.Corner).ToList();
        CollectionAssert.AreEquivalent(new[] { SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn }, between);

        var ordered = ring.OrderBy(corner => corner.Sector.Y).ThenBy(corner => corner.Sector.X).ThenBy(corner => corner.Corner).ToList();
        CollectionAssert.AreEqual(ordered, ring.ToList());
        Assert.AreEqual(new VectorInt2(-1, -1), ring[0].Sector);
    }

    [TestMethod]
    public void AnEmptyRegionHasNoRing()
        => Assert.AreEqual(0, SectorRegionRing.CornersAround(SectorRegion.Empty).Count);
}
