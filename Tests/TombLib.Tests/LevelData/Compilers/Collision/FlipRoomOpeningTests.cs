using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Collision;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Compilers.Collision;

/// <summary>
/// A floor over a pool that opens with a flip map, such as a pane of glass: Lara stands on it before the flip and falls through after it. A pool is a room
/// of its own, so the pane is the floor portal between the rooms.
/// </summary>
[TestClass]
public class FlipRoomOpeningTests
{
    private const int PoolDepth = 8 * Level.FullClickHeight;

    private static readonly RectangleInt2 s_pane = new(2, 2, 3, 3);
    private static readonly VectorInt2 s_sector = new(2, 2);

    [TestMethod]
    public void AFloorPortalCanBeSolidInTheBaseRoomAndOpenInTheFlipRoom()
    {
        (Room hall, Room flipped, Room pool) = Build();

        hall.Portals.Single().Opacity = PortalOpacity.SolidFaces;

        Assert.IsFalse(IsOpen(hall), "The solid portal holds Lara.");
        Assert.IsTrue(IsOpen(flipped), "The portal of the flip room has its own opacity.");

        // The ceiling of the pool is one portal for both versions of the hall, so it is no pane from below.
        Assert.IsTrue(RoomSectorShape.Read(pool, s_sector, SectorShapeRules.TombEngine).Ceiling.HasPortal);
    }

    [TestMethod]
    public void AGhostBlockOverThePortalOfOneVersionClosesItInBothVersions()
    {
        (Room hall, Room flipped, _) = Build(static (builder, _) =>
        {
            for (int x = s_pane.X0; x <= s_pane.X1; x++)
            {
                for (int z = s_pane.Y0; z <= s_pane.Y1; z++)
                    builder.GhostBlock(x, z, Raised(), default);
            }
        });

        Assert.IsFalse(IsOpen(hall), "The ghost block holds Lara.");
        Assert.IsFalse(IsOpen(flipped), "A portal leads through only where it does in both versions of the room.");
    }

    private static bool IsOpen(Room room)
        => RoomSectorShape.Read(room, s_sector, SectorShapeRules.TombEngine).Floor.HasPortal;

    private static SectorSurface Raised()
    {
        var surface = new SectorSurface();
        surface.SetHeight(Level.FullClickHeight);

        return surface;
    }

    private static (Room Hall, Room Flipped, Room Pool) Build(Action<RoomBuilder, RoomBuilder>? change = null)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 6);
        RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(0, -PoolDepth, 0), ceiling: PoolDepth);
        RoomBuilder flipped = builder.AddFlipRoom(hall.Room, group: 0);

        hall.Portal(s_pane, PortalDirection.Floor, pool.Room);
        change?.Invoke(hall, flipped);
        builder.Build();

        return (hall.Room, flipped.Room, pool.Room);
    }
}
