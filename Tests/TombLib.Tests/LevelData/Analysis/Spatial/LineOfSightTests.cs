using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Analysis.Spatial;

/// <summary>A line of sight runs through open space and portals, and stops at the first wall, floor or ceiling in its way.</summary>
[TestClass]
public class LineOfSightTests
{
    private const int Row = SpatialLevels.Row;

    [TestMethod]
    public void ALineThroughAWallPortal_IsClear_AndPassesBothRooms()
    {
        (MovementRules rules, Room west, Room east) = SpatialLevels.TwoRooms();

        SightResult sight = LineOfSight.Check(rules.Space, SpatialLevels.Middle(west, 1, 1, 1000.0f), SpatialLevels.Middle(east, 6, 3, 1500.0f));

        Assert.IsTrue(sight.Clear);
        CollectionAssert.AreEqual(new[] { west, east }, sight.Rooms.ToArray());
        Assert.AreEqual(sight.Length, sight.ClearLength);
    }

    [TestMethod]
    public void AWallBetweenBlocksTheLine_WhereItStands()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Walls(new RectangleInt2(5, Row, 5, Row)));

        SightResult sight = LineOfSight.Check(rules.Space, SpatialLevels.Middle(corridor, 2, Row, 1000.0f), SpatialLevels.Middle(corridor, 8, Row, 1000.0f));

        Assert.IsFalse(sight.Clear);
        Assert.AreEqual(SightBlock.Wall, sight.Block);
        Assert.AreEqual(5.0f * Level.SectorSizeUnit, sight.BlockedAt?.X ?? 0.0f, 1.0f);
        Assert.AreEqual(2.5f * Level.SectorSizeUnit, sight.ClearLength, 1.0f);
    }

    [TestMethod]
    public void ARaisedFloorBlocksALowLine_ButNotAHighOne()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Floor(new RectangleInt2(5, Row, 5, Row), 1024));
        LevelSpace space = rules.Space;

        SightResult low = LineOfSight.Check(space, SpatialLevels.Middle(corridor, 2, Row, 500.0f), SpatialLevels.Middle(corridor, 8, Row, 500.0f));
        SightResult high = LineOfSight.Check(space, SpatialLevels.Middle(corridor, 2, Row, 1500.0f), SpatialLevels.Middle(corridor, 8, Row, 1500.0f));

        Assert.AreEqual(SightBlock.Floor, low.Block);
        Assert.IsTrue(high.Clear);
    }

    [TestMethod]
    public void ALineDownThroughAFloorPortalIntoWater_IsClear()
    {
        (MovementRules rules, Room bank, Room pool) = SpatialLevels.BankAndPool();

        SightResult sight = LineOfSight.Check(rules.Space, SpatialLevels.Middle(bank, 2, Row, 1500.0f), SpatialLevels.Middle(bank, 5, Row, -1500.0f));

        Assert.IsTrue(sight.Clear);
        Assert.AreEqual(pool, sight.Rooms[^1]);
    }

    [TestMethod]
    public void ALineFromInsideAWall_SaysItsStartIsNotOpen()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(static _ => { });

        SightResult sight = LineOfSight.Check(rules.Space, SpatialLevels.Middle(corridor, 2, Row, -100.0f), SpatialLevels.Middle(corridor, 8, Row, 500.0f));

        Assert.AreEqual(SightBlock.StartNotOpen, sight.Block);
    }
}
