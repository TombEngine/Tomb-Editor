using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Analysis.Spatial;

/// <summary>
/// A world point is found in the room whose open space holds it, through the portals of the column, and a point outside the open space says how it misses it.
/// </summary>
[TestClass]
public class LevelSpaceTests
{
    private const int Row = SpatialLevels.Row;

    [TestMethod]
    public void APointInTheWaterBelowAFloorPortal_IsInThePool_AndItsColumnRunsUpToTheCeilingOfTheBank()
    {
        (MovementRules rules, Room bank, Room pool) = SpatialLevels.BankAndPool();

        PointProbe probe = rules.Space.Probe(SpatialLevels.Middle(bank, 5, Row, -1000.0f));

        Assert.AreEqual(PointPlace.Open, probe.Place);
        Assert.AreEqual(pool, probe.Cell?.Room);
        Assert.AreEqual(-2048.0f, probe.Span?.Floor);
        Assert.AreEqual(3072.0f, probe.Span?.Ceiling, "The ceiling of the column is the one of the bank, above the portal.");
        Assert.AreEqual(bank, probe.Span?.CeilingCell.Room);
        Assert.AreEqual(2, probe.Column.Count, "Both rooms are over the world sector.");
    }

    [TestMethod]
    public void APointOutsideTheOpenSpace_SaysWhereItIs()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Floor(new RectangleInt2(3, Row, 3, Row), 1024));
        LevelSpace space = rules.Space;

        Assert.AreEqual(PointPlace.BelowFloor, space.Probe(SpatialLevels.Middle(corridor, 3, Row, 512.0f)).Place);
        Assert.AreEqual(PointPlace.AboveCeiling, space.Probe(SpatialLevels.Middle(corridor, 2, Row, 4000.0f)).Place);
        Assert.AreEqual(PointPlace.OutsideRooms, space.Probe(SpatialLevels.Middle(corridor, 2, 10, 512.0f)).Place);

        // The border walls belong to no open sector, so a point in one is outside every room.
        Assert.AreEqual(PointPlace.OutsideRooms, space.Probe(SpatialLevels.Middle(corridor, 2, 0, 512.0f)).Place);
    }

    [TestMethod]
    public void APointOnASlopeIsAboveOrBelowItsFloorByTheHeightOfThePlaneThere()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.FloorSlope(new RectangleInt2(2, Row, 2, Row), TombLib.LevelData.SectorEnums.Direction.PositiveX, 1024));
        var point = new Vector3((corridor.Position.X + 2.75f) * Level.SectorSizeUnit, 700.0f, (Row + 0.5f) * Level.SectorSizeUnit);

        Assert.AreEqual(PointPlace.BelowFloor, rules.Space.Probe(point).Place, "Three quarters up the slope the floor is at 768.");
        Assert.AreEqual(PointPlace.Open, rules.Space.Probe(point with { Y = 800.0f }).Place);
    }

    [TestMethod]
    public void AStepThroughAWallPortalLandsInTheSectorOfTheNextRoom()
    {
        (MovementRules rules, Room west, Room east) = SpatialLevels.TwoRooms();

        Assert.AreEqual(new RoomCell(east, 1, 2), rules.Space.Step(new RoomCell(west, 6, 2), TombLib.LevelData.SectorEnums.Direction.PositiveX));
        Assert.AreEqual(new RoomCell(east, 1, 2), rules.Space.CellOf(west, 7, 2), "The portal sector itself stands for the sector behind it.");
        Assert.IsNull(rules.Space.CellOf(west, 7, 4), "A border wall is no open sector.");
    }
}
