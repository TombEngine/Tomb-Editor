using TombLib.Data.Tests.Infrastructure;

namespace TombLib.Data.Tests.LevelData.SectorGeometry;

/// <summary>
/// The faces of a wall cover it exactly, whatever the heights of the two sectors, or of the two halves of one sector, are: no hole, no two faces in one place, and no face that is
/// twisted, turned round or without an area. The tests go through the orders that the heights can have, so they do not depend on a choice of example heights.
/// </summary>
[TestClass]
public class SectorWallDataTests
{
    [TestMethod]
    [DataRow(WallKind.OpenSector)]
    [DataRow(WallKind.OpenSectorWithDiagonalStep)]
    [DataRow(WallKind.SolidWall)]
    [DataRow(WallKind.OpenSideOfDiagonalWall)]
    [DataRow(WallKind.DiagonalWall)]
    [DataRow(WallKind.DiagonalFloorStep)]
    [DataRow(WallKind.DiagonalCeilingStep)]
    public void AWallWithoutExtraSplitsIsCoveredExactly(WallKind kind)
        => WallCases.AssertNoFault(kind, floorSplits: 0, ceilingSplits: 0);

    [TestMethod]
    [DataRow(WallKind.OpenSector)]
    [DataRow(WallKind.OpenSectorWithDiagonalStep)]
    [DataRow(WallKind.SolidWall)]
    [DataRow(WallKind.OpenSideOfDiagonalWall)]
    [DataRow(WallKind.DiagonalWall)]
    [DataRow(WallKind.DiagonalFloorStep)]
    [DataRow(WallKind.DiagonalCeilingStep)]
    public void AWallWithExtraSplitsIsCoveredExactly(WallKind kind)
    {
        WallCases.AssertNoFault(kind, floorSplits: 1, ceilingSplits: 1);

        // Two splits on the floor and two on the ceiling make 1.9 million walls of a kind, so one in 53 is checked.
        WallCases.AssertNoFault(kind, floorSplits: 2, ceilingSplits: 2, every: 53);
    }

    // The splits of a sector follow its main half, so on the sides of the step half, which has its own heights, one can be above the floor. Behind a portal, a split of the border wall that the
    // sector behind has not can be above the splits of that sector.
    [TestMethod]
    [DataRow(WallKind.OpenSector)]
    [DataRow(WallKind.OpenSectorWithDiagonalStep)]
    [DataRow(WallKind.SolidWall)]
    [DataRow(WallKind.OpenSideOfDiagonalWall)]
    public void AWallWithASplitPastTheOneBeforeItIsCoveredExactly(WallKind kind)
    {
        WallCases.AssertNoFault(kind, floorSplits: 1, ceilingSplits: 0, every: 3, splitsInOrder: false);
        WallCases.AssertNoFault(kind, floorSplits: 0, ceilingSplits: 1, every: 3, splitsInOrder: false);
        WallCases.AssertNoFault(kind, floorSplits: 2, ceilingSplits: 0, every: 101, splitsInOrder: false);
        WallCases.AssertNoFault(kind, floorSplits: 0, ceilingSplits: 2, every: 101, splitsInOrder: false);
    }
}
