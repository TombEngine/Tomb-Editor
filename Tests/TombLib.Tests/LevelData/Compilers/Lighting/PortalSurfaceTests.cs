using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData.Compilers.Lighting;

/// <summary>
/// The vertices of a hall and its pool that reflect or move because they lie on the surface of the water. The surface is where the two rooms meet, so the
/// height of any other square of the rooms has nothing to do with it.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public class PortalSurfaceTests
{
    private const int PoolDepth = 1024;
    private const ushort Movement = 0x2000;
    private const ushort Glow = 0x4000;

    // The hall has 4 x 4 corners at the pool, and the 2 x 2 in the middle are not at its edge.
    private static readonly RectangleInt2 s_pool = new(1, 1, 3, 3);
    private static readonly WaterEffects s_wholePool = new(Reflecting: 16, MovingAbove: 4, MovingBelow: 4);

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AFlatHall_ReflectsAndMovesOverTheWholePool(TRVersion.Game version)
        => Assert.AreEqual(s_wholePool, Compile(version));

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ALowerSquareElsewhereInTheHall_ChangesNothingAtThePool(TRVersion.Game version)
        => Assert.AreEqual(s_wholePool, Compile(version, (hall, _) => hall.Floor(new RectangleInt2(6, 6, 6, 6), -256)));

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AHigherCeilingElsewhereInThePool_ChangesNothingAtItsSurface(TRVersion.Game version)
        => Assert.AreEqual(s_wholePool, Compile(version, (_, pool) => pool.Ceiling(new RectangleInt2(6, 6, 6, 6), PoolDepth + 256)));

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void APoolOnTwoLevels_ReflectsOnBoth(TRVersion.Game version)
    {
        WaterEffects effects = Compile(version, static (hall, pool) =>
        {
            var upper = new RectangleInt2(3, 1, 3, 3);
            hall.Floor(upper, 256);
            pool.Ceiling(upper, PoolDepth + 256);
        });

        // 3 x 4 corners below and 2 x 4 above, with the four on the step at both heights.
        Assert.AreEqual(20, effects.Reflecting);
    }

    // Compiles a hall with the reflection effect above a pool of water whose surface is drawn, so that it has vertices that can move.
    private static WaterEffects Compile(TRVersion.Game version, Action<RoomBuilder, RoomBuilder>? change = null)
    {
        Room? hall = null;
        Room? pool = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder upper = builder.AddRoom("Hall", 8, 8);
            RoomBuilder lower = builder.AddRoom("Pool", 8, 8, new VectorInt3(0, -PoolDepth, 0), ceiling: PoolDepth);

            hall = upper.Room;
            hall.Properties.LightEffect = RoomLightEffect.Reflection;
            hall.Properties.LightEffectStrength = 2;

            pool = lower.Room;
            pool.Properties.Type = RoomType.Water;
            pool.Properties.LightEffect = RoomLightEffect.None;
            pool.Properties.LightEffectStrength = 3;

            upper.Portal(s_pool, PortalDirection.Floor, pool);
            change?.Invoke(upper, lower);

            foreach (PortalInstance portal in hall.Portals.Concat(pool.Portals))
                portal.Opacity = PortalOpacity.TraversableFaces;
        }, version);

        CompiledRooms rooms = CompiledRooms.Of(level);

        if (level.IsTombEngine)
        {
            return new WaterEffects(rooms.TombEngine(hall!).Vertices.Count(vertex => vertex.Glow != 0), rooms.TombEngine(hall!).Vertices.Count(vertex => vertex.Move != 0),
                rooms.TombEngine(pool!).Vertices.Count(vertex => vertex.Move != 0));
        }

        return new WaterEffects(Count(rooms, hall!, Glow), Count(rooms, hall!, Movement), Count(rooms, pool!, Movement));
    }

    private static int Count(CompiledRooms rooms, Room room, ushort attribute)
        => rooms.Classic(room).Vertices.Count(vertex => (vertex.Attributes & attribute) != 0);

    /// <summary>How many vertices of the hall reflect, and how many of the hall and of the pool move.</summary>
    private sealed record WaterEffects(int Reflecting, int MovingAbove, int MovingBelow);
}
