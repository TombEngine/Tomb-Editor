using System.Numerics;
using TombEditor.Navigation;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Navigation;

/// <summary>
/// The room that a look given by points starts from: the room whose box (its sectors, from its lowest floor to its highest ceiling) holds the point, never a flip room.
/// </summary>
[TestClass]
public sealed class LookRoomsTests
{
    [TestMethod]
    public void APointFindsTheRoomWhoseSpaceHoldsIt_NeverAFlipRoom_AndNothingOutsideEveryRoom()
    {
        var level = Level.CreateSimpleLevel();
        var lower = new Room(level, 6, 6, Vector3.One, "Lower") { Position = new VectorInt3(10, 0, 4) };
        var upper = new Room(level, 6, 6, Vector3.One, "Upper") { Position = new VectorInt3(10, 4096, 4) };
        var flipped = new Room(level, 6, 6, Vector3.One, "Flipped") { Position = new VectorInt3(10, 0, 4) };

        level.Rooms[0] = flipped;
        level.Rooms[1] = lower;
        level.Rooms[2] = upper;
        lower.AlternateRoom = flipped;
        flipped.AlternateBaseRoom = lower;

        Assert.AreSame(lower, LookRooms.Holding(level, new Vector3(12.5f * Level.SectorSizeUnit, 1024.0f, 6.5f * Level.SectorSizeUnit)), "The flip room in an earlier slot is left out.");
        Assert.AreSame(upper, LookRooms.Holding(level, new Vector3(12.5f * Level.SectorSizeUnit, 5000.0f, 6.5f * Level.SectorSizeUnit)));
        Assert.IsNull(LookRooms.Holding(level, new Vector3(12.5f * Level.SectorSizeUnit, 3500.0f, 6.5f * Level.SectorSizeUnit)), "Between the ceiling of one room and the floor of the other.");
        Assert.IsNull(LookRooms.Holding(level, new Vector3(16.5f * Level.SectorSizeUnit, 1024.0f, 6.5f * Level.SectorSizeUnit)), "Past the last sector of the rooms.");
    }
}
