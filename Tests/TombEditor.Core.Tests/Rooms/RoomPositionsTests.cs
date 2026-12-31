using System.Linq;
using System.Numerics;
using TestSupport;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Rooms;

[TestClass]
public sealed class RoomPositionsTests
{
    [TestMethod]
    public void AMoveGivesTheRoomsOnBothSidesOfAPortalThatIsTornApart()
    {
        Room[] rooms = CreateRow();

        var changed = RoomPositions.Move(rooms.Take(2).ToHashSet(), new VectorInt3(1, 256, -2));

        CollectionAssert.AreEquivalent(new[] { rooms[1], rooms[2] }, changed.ToArray());
        Assert.AreEqual(new VectorInt3(1, 256, -2), rooms[0].Position);
        Assert.AreEqual(new VectorInt3(9, 256, -2), rooms[1].Position);
        Assert.AreEqual(new VectorInt3(16, 0, 0), rooms[2].Position);
    }

    [TestMethod]
    public void AMoveOfAllConnectedRoomsLeavesNothingToRebuild()
        => Assert.AreEqual(0, RoomPositions.Move(CreateRow().ToHashSet(), new VectorInt3(0, 256, 0)).Count);

    [TestMethod]
    public void AMoveGivesTheFlipRoomOfARoomThatStays()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder moved = builder.AddRoom("Moved", 10, 10);
        Room stays = builder.AddRoom("Stays", 10, 10, new VectorInt3(8, 0, 0)).Room;
        Room flipped = builder.AddFlipRoom(stays, 1).Room;

        moved.Portal(new RectangleInt2(9, 1, 9, 8), PortalDirection.WallPositiveX, stays);

        CollectionAssert.AreEquivalent(new[] { moved.Room, stays, flipped }, RoomPositions.Move(new HashSet<Room> { moved.Room }, new VectorInt3(0, 256, 0)).ToArray());
    }

    // Three rooms in a row, each with a portal to the next.
    private static Room[] CreateRow()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room[] rooms = [.. Enumerable.Range(0, 3).Select(index => new Room(level, 10, 10, Vector3.One, $"Room {index}") { Position = new VectorInt3(8 * index, 0, 0) })];

        for (int slot = 0; slot < rooms.Length; slot++)
            level.Rooms[slot] = rooms[slot];

        for (int index = 0; index < 2; index++)
            rooms[index].AddObject(level, new PortalInstance(new RectangleInt2(9, 1, 9, 8), PortalDirection.WallPositiveX, rooms[index + 1]));

        return rooms;
    }
}
