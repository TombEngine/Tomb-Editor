using TestSupport;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Compilers.TombEngine;

/// <summary>
/// The flag of a room from which the horizon cannot be seen: neither the room nor one behind its portals shows it. TombEngine draws no lens flare of the
/// sun while the camera is in such a room.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public class HorizonFlagTests
{
    private const int NotNearHorizon = 0x0040;

    [TestMethod]
    public void ARoomBesideOneWithAHorizon_IsNearIt()
    {
        (Room yard, Room gate, Room cellar, Level level) = Build();

        yard.Properties.FlagHorizon = true;
        CompiledRooms rooms = CompiledRooms.Of(level);

        Assert.IsFalse(HasFlag(rooms, yard));
        Assert.IsFalse(HasFlag(rooms, gate));
        Assert.IsTrue(HasFlag(rooms, cellar));
    }

    [TestMethod]
    public void AFlipRoom_LooksAtTheFlipRoomBesideIt()
    {
        (Room yard, Room gate, _, Level level) = Build(flipped: true);

        yard.AlternateRoom.Properties.FlagHorizon = true;
        CompiledRooms rooms = CompiledRooms.Of(level);

        Assert.IsTrue(HasFlag(rooms, gate));
        Assert.IsFalse(HasFlag(rooms, gate.AlternateRoom));
    }

    private static bool HasFlag(CompiledRooms rooms, Room room)
        => (rooms.TombEngine(room).Flags & NotNearHorizon) != 0;

    // Three rooms in a row.
    private static (Room Yard, Room Gate, Room Cellar, Level Level) Build(bool flipped = false)
    {
        var builders = new List<RoomBuilder>();

        Level level = CompileLevels.Build(builder =>
        {
            for (int i = 0; i < 3; i++)
                builders.Add(builder.AddRoom("Room " + i, 6, 6, new VectorInt3(i * 4, 0, 0)));

            if (flipped)
            {
                builder.AddFlipRoom(builders[0].Room, 1);
                builder.AddFlipRoom(builders[1].Room, 1);
            }

            for (int i = 0; i < 2; i++)
                builders[i].Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, builders[i + 1].Room);
        }, TRVersion.Game.TombEngine);

        return (builders[0].Room, builders[1].Room, builders[2].Room, level);
    }
}
