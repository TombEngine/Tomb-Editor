using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding;

/// <summary>
/// Where enemies go after a flip map. The boxes and overlaps of that state must follow the floors of the flip rooms, also where the way leads through a
/// portal, which always names the base room, and where a box has the same place and height in both states.
/// </summary>
[TestClass]
public class FlipRoomPathfindingTests
{
    private const int Pit = -4 * Level.FullClickHeight;

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEnemyWalksOutOfAPitThatTheFlipMapFilled_IntoTheNextRoom(TRVersion.Game version)
    {
        (EnemyReachOutcome before, EnemyReachOutcome after) = CrossWallPortal(version, pitFloor: Pit, flippedPitFloor: 0);

        Assert.AreEqual(EnemyReachOutcome.OtherZone, before);
        Assert.AreEqual(EnemyReachOutcome.Reachable, after);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEnemyDoesNotWalkIntoTheNextRoom_OutOfAPitThatTheFlipMapDug(TRVersion.Game version)
    {
        (EnemyReachOutcome before, EnemyReachOutcome after) = CrossWallPortal(version, pitFloor: 0, flippedPitFloor: Pit);

        Assert.AreEqual(EnemyReachOutcome.Reachable, before);
        Assert.AreEqual(EnemyReachOutcome.OtherZone, after);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEnemyWalksOverAFloorThatTheFlipMapRaisedInTheRoomBelow(TRVersion.Game version)
    {
        Room? hall = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder upper = builder.AddRoom("Hall", 9, 6);
            RoomBuilder lower = builder.AddRoom("Shaft", 9, 6, new VectorInt3(0, -2048, 0), ceiling: 2048);
            hall = upper.Room;

            builder.AddFlipRoom(hall, 1);
            builder.AddFlipRoom(lower.Room, 1).Floor(new RectangleInt2(3, 1, 5, 4), 2048 - Level.FullClickHeight);
            upper.Portal(new RectangleInt2(3, 1, 5, 4), PortalDirection.Floor, lower.Room);
        }, version);

        (EnemyReachOutcome before, EnemyReachOutcome after) = Find(level, hall!, new VectorInt2(1, 2), hall!, new VectorInt2(7, 2));

        Assert.AreEqual(EnemyReachOutcome.OtherZone, before);
        Assert.AreEqual(EnemyReachOutcome.Reachable, after);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEnemyStepsOntoAFloorThatTheFlipMapRaised_BesideAFloorThatStays(TRVersion.Game version)
    {
        Room? hall = null;

        Level level = CompileLevels.Build(builder =>
        {
            var pit = new RectangleInt2(3, 1, 5, 4);
            RoomBuilder room = builder.AddRoom("Hall", 9, 6);
            hall = room.Room;

            room.Floor(pit, Pit);
            builder.AddFlipRoom(hall, 1).Floor(pit, -Level.FullClickHeight);
        }, version);

        (EnemyReachOutcome before, EnemyReachOutcome after) = Find(level, hall!, new VectorInt2(1, 2), hall!, new VectorInt2(7, 2));

        Assert.AreEqual(EnemyReachOutcome.OtherZone, before);
        Assert.AreEqual(EnemyReachOutcome.Reachable, after);
    }

    // Whether an enemy gets from a room to the one behind a wall portal and back. The floor of the first room changes with the flip map, the second has none.
    private static (EnemyReachOutcome Before, EnemyReachOutcome After) CrossWallPortal(TRVersion.Game version, int pitFloor, int flippedPitFloor)
    {
        Room? pit = null;
        Room? side = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder first = builder.AddRoom("Pit", 8, 6);
            RoomBuilder second = builder.AddRoom("Side", 8, 6, new VectorInt3(6, 0, 0));
            pit = first.Room;
            side = second.Room;

            first.Floor(new RectangleInt2(1, 1, 6, 4), pitFloor);
            builder.AddFlipRoom(pit, 1).Floor(new RectangleInt2(1, 1, 6, 4), flippedPitFloor);
            first.Portal(new RectangleInt2(7, 1, 7, 4), PortalDirection.WallPositiveX, side);
        }, version);

        return Find(level, pit!, new VectorInt2(3, 2), side!, new VectorInt2(3, 2));
    }

    // Looks for the way there and the way back, before and after the flip map.
    private static (EnemyReachOutcome Before, EnemyReachOutcome After) Find(Level level, Room from, VectorInt2 start, Room to, VectorInt2 end)
    {
        PathfindingPreview preview = PathfindingPreview.Build(level);

        return (InState(flipped: false), InState(flipped: true));

        EnemyReachOutcome InState(bool flipped)
        {
            var startPlace = new EnemyPlace(flipped ? from.AlternateRoom ?? from : from, start.X, start.Y);
            var endPlace = new EnemyPlace(flipped ? to.AlternateRoom ?? to : to, end.X, end.Y);

            EnemyReachOutcome there = EnemyReach.Find(preview, EnemyZone.Basic, flipped, startPlace, endPlace).Outcome;
            EnemyReachOutcome back = EnemyReach.Find(preview, EnemyZone.Basic, flipped, endPlace, startPlace).Outcome;
            Assert.AreEqual(there, back, "The way back differs.");

            return there;
        }
    }
}
