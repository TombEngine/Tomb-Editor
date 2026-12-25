using System.Numerics;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Rooms;

/// <summary>Which room the camera is in.</summary>
[TestClass]
public sealed class RoomAtPositionTests
{
    [TestMethod]
    [DataRow(0.0f, 0.0f, 0.0f, 0)]
    [DataRow(9215.0f, 1024.0f, 9215.0f, 0)]
    [DataRow(9217.0f, 1024.0f, 5000.0f, 1)]
    [DataRow(-1.0f, 1024.0f, 5000.0f, null)]
    [DataRow(5000.0f, -1.0f, 5000.0f, null)]
    [DataRow(5000.0f, 1000000.0f, 5000.0f, null)]
    [DataRow(5000.0f, 1024.0f, 9217.0f, null)]
    public void ARoomReachesFromTheOuterSideOfItsFirstWallToTheInnerSideOfItsLast(float x, float y, float z, int? expected)
    {
        Level level = CreateLevel();

        Assert.AreSame(expected is int slot ? level.Rooms[slot] : null, RoomAtPosition.Find(level, new Vector3(x, y, z), level.Rooms[0]));
    }

    [TestMethod]
    public void OfTwoRoomsAtOnePlaceItIsTheOneOfTheSideThatTheSelectedRoomIsOn()
    {
        Level level = CreateLevel();
        Room baseRoom = level.Rooms[1];
        var flipped = new Room(level, 10, 10, Vector3.One, "Flipped") { Position = baseRoom.Position };
        var position = new Vector3(13000.0f, 512.0f, 5000.0f);

        // The flip room comes first, so that the order of the rooms does not decide.
        level.Rooms[2] = baseRoom;
        level.Rooms[1] = flipped;
        baseRoom.AlternateRoom = flipped;
        baseRoom.AlternateGroup = 0;
        flipped.AlternateBaseRoom = baseRoom;
        flipped.AlternateGroup = 0;

        Assert.AreSame(baseRoom, RoomAtPosition.Find(level, position, level.Rooms[0]));
        Assert.AreSame(flipped, RoomAtPosition.Find(level, position, flipped));
        Assert.IsNull(RoomAtPosition.Find(level, new Vector3(5000.0f, 512.0f, 5000.0f), flipped));
        Assert.AreSame(flipped, RoomAtPosition.Find(level, position, null), "Without a selected room it is the first one.");
    }

    // Two rooms side by side whose floor is at zero; they overlap by their walls.
    private static Level CreateLevel()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);

        level.Rooms[0] = new Room(level, 10, 10, Vector3.One, "First");
        level.Rooms[1] = new Room(level, 10, 10, Vector3.One, "Second") { Position = new VectorInt3(8, 0, 0) };
        return level;
    }
}
