using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Analysis.Spatial;

/// <summary>A line of sight runs through open space and portals, and stops at the first wall, floor or ceiling in its way.</summary>
[TestClass]
public class LineOfSightTests
{
    private const int Row = SpatialLevels.Row;

    // The line of the hall tests runs along X or Z in this row of the hall, through the middle of its sectors.
    private const int HallRow = 5;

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

    [TestMethod]
    [DataRow(true, DisplayName = "along X")]
    [DataRow(false, DisplayName = "along Z")]
    public void ALineFromASideOfASector_TowardTheLowerSide_IsBlockedByAWallWhereItStands(bool alongX)
    {
        LevelSpace space = Hall(room => room.Walls(Sector(alongX, 4)));

        SightResult sight = LineOfSight.Check(space, Across(alongX, 8.0f, 1000.0f), Across(alongX, 1.5f, 1000.0f));

        Assert.AreEqual(SightBlock.Wall, sight.Block);
        Assert.AreEqual(5.0f * Level.SectorSizeUnit, Along(alongX, sight.BlockedAt ?? default), 1.0f);
        Assert.AreEqual(3.0f * Level.SectorSizeUnit, sight.ClearLength, 1.0f);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "along X")]
    [DataRow(false, DisplayName = "along Z")]
    public void ALineFromASideOfASector_TowardTheLowerSide_IsBlockedByTheFloorOfTheSectorItEnters(bool alongX)
    {
        // Sector 7 rises toward the lower side, from 0 at the start of the line to 1024 a sector further.
        LevelSpace space = Hall(room => room.FloorSlope(Sector(alongX, 7), alongX ? Direction.NegativeX : Direction.NegativeZ, 1024));

        SightResult sight = LineOfSight.Check(space, Across(alongX, 8.0f, 300.0f), Across(alongX, 1.5f, 300.0f));

        // The line at 300 meets the floor 300 units into sector 7; it is blocked at the first sample past that, within sector 7.
        float blockedAt = Along(alongX, sight.BlockedAt ?? default);

        Assert.AreEqual(SightBlock.Floor, sight.Block);
        Assert.AreEqual(7, alongX ? sight.BlockedIn?.X : sight.BlockedIn?.Z);
        Assert.IsTrue(blockedAt > 7.0f * Level.SectorSizeUnit && blockedAt < 8.0f * Level.SectorSizeUnit - 300.0f, $"Blocked at {blockedAt}.");
    }

    [TestMethod]
    [DataRow(true, DisplayName = "along X")]
    [DataRow(false, DisplayName = "along Z")]
    public void ALineBetweenTheFacesOfTwoWalls_IsClear(bool alongX)
    {
        // The line starts on the face of the wall in sector 8 and runs away from it, and ends on the face of the wall in sector 2.
        LevelSpace space = Hall(room => room.Walls(Sector(alongX, 8)).Walls(Sector(alongX, 2)));

        SightResult down = LineOfSight.Check(space, Across(alongX, 8.0f, 1000.0f), Across(alongX, 3.0f, 1000.0f));
        SightResult up = LineOfSight.Check(space, Across(alongX, 3.0f, 1000.0f), Across(alongX, 8.0f, 1000.0f));

        Assert.IsTrue(down.Clear, $"down: {down.Block}");
        Assert.IsTrue(up.Clear, $"up: {up.Block}");
    }

    // A hall of 12 by 12 sectors at the origin, so world and room sectors are the same.
    private static LevelSpace Hall(Action<RoomBuilder> shape)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 12, 12);

        shape(hall);
        return new LevelSpace(builder.Build());
    }

    private static RectangleInt2 Sector(bool alongX, int along)
        => alongX ? new RectangleInt2(along, HallRow, along, HallRow) : new RectangleInt2(HallRow, along, HallRow, along);

    // A point of the line of the hall, at a distance along it in sectors and a height above the floor.
    private static Vector3 Across(bool alongX, float sectors, float height)
    {
        float along = sectors * Level.SectorSizeUnit;
        float middle = (HallRow + 0.5f) * Level.SectorSizeUnit;

        return alongX ? new Vector3(along, height, middle) : new Vector3(middle, height, along);
    }

    private static float Along(bool alongX, Vector3 point)
        => alongX ? point.X : point.Z;
}
