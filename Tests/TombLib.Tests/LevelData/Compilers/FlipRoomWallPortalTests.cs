using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The rooms that the walls of a flip room lead to. A wall under an opening in the ceiling leads to the room above, so that Lara can climb on, and so does
/// the corner of a room to the room behind the wall beside it. The compiler reads the sectors of the other room for that, which must be those of the flip
/// room that is there at the same time.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public class FlipRoomWallPortalTests
{
    private const int LowerHeight = 2048;
    private const ushort WallPortal = 0x8001;

    private static readonly VectorInt2 s_wall = new(3, 3);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void AWallUnderASquareThatTheFlipMapOpens_LeadsUpInTheFlipRoomOnly(TRVersion.Game version)
    {
        (bool leadsUp, bool flippedLeadsUp) = CompileLedge(version, isOpenAbove: false, isOpenAboveFlipped: true);

        Assert.IsFalse(leadsUp);
        Assert.IsTrue(flippedLeadsUp);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void AWallUnderASquareThatTheFlipMapCloses_LeadsUpInTheBaseRoomOnly(TRVersion.Game version)
    {
        (bool leadsUp, bool flippedLeadsUp) = CompileLedge(version, isOpenAbove: true, isOpenAboveFlipped: false);

        Assert.IsTrue(leadsUp);
        Assert.IsFalse(flippedLeadsUp);
    }

    [TestMethod]
    public void TheCornerOfAFlipRoom_LeadsOnOnlyWhereTheFlipRoomBehindTheWallIsOpen()
    {
        Room? room = null;
        Room? behind = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder first = builder.AddRoom("Room", 6, 6);
            RoomBuilder second = builder.AddRoom("Behind", 6, 6, new VectorInt3(0, 0, -4));
            RoomBuilder third = builder.AddRoom("Beside", 6, 6, new VectorInt3(-4, 0, -4));
            room = first.Room;
            behind = second.Room;

            builder.AddFlipRoom(room, 1);
            builder.AddFlipRoom(behind, 1);
            first.Portal(new RectangleInt2(1, 0, 4, 0), PortalDirection.WallNegativeZ, behind);
            second.Portal(new RectangleInt2(0, 1, 0, 4), PortalDirection.WallNegativeX, third.Room);

            behind.AlternateRoom.Portals.Single(portal => portal.Direction == PortalDirection.WallNegativeX).Opacity = PortalOpacity.SolidFaces;
        }, TRVersion.Game.TombEngine);

        CompiledRooms rooms = CompiledRooms.Of(level);

        // The sector in the corner is the first one of a room.
        Assert.AreEqual(level.ExistingRooms.ToList().IndexOf(behind!), rooms.TombEngine(room!).Sectors[0].WallPortal);
        Assert.AreEqual(-1, rooms.TombEngine(room!.AlternateRoom).Sectors[0].WallPortal);
    }

    // Compiles a wall in the middle of a room under the ceiling portal to another room, which is open or a wall above it, and reads whether the wall leads up.
    private static (bool Base, bool Flipped) CompileLedge(TRVersion.Game version, bool isOpenAbove, bool isOpenAboveFlipped)
    {
        Room? lower = null;

        Level level = CompileLevels.Build(builder =>
        {
            var wall = new RectangleInt2(s_wall, s_wall);
            RoomBuilder below = builder.AddRoom("Below", 8, 8, ceiling: LowerHeight).Walls(wall);
            RoomBuilder above = builder.AddRoom("Above", 8, 8, new VectorInt3(0, LowerHeight, 0));
            RoomBuilder flippedAbove = builder.AddFlipRoom(above.Room, 1);
            lower = below.Room;

            builder.AddFlipRoom(lower, 1);

            if (!isOpenAbove)
                above.Walls(wall);

            if (!isOpenAboveFlipped)
                flippedAbove.Walls(wall);

            below.Portal(new RectangleInt2(1, 1, 6, 6), PortalDirection.Ceiling, above.Room);
        }, version);

        CompiledRooms rooms = CompiledRooms.Of(level);
        var floorData = (List<ushort>)CompilerStateText.RequiredField(rooms.Compiler, "_floorData");

        return (LeadsUp(lower!), LeadsUp(lower!.AlternateRoom));

        bool LeadsUp(Room room)
        {
            tr_room compiled = rooms.Classic(room);
            return floorData[compiled.Sectors[(s_wall.X * compiled.NumZSectors) + s_wall.Y].FloorDataIndex] == WallPortal;
        }
    }
}
