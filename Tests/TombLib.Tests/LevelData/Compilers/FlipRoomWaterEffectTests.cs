using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The light effects that a room takes from the room behind a portal (the reflection above water, the moving surface and the strength of both) when the two rooms
/// have flip rooms. A portal always names the base room behind it, but a flip room is seen together with the flip rooms of its own group, so its effects follow
/// those: a pool that a flip map fills must look in the game like a pool that is full from the start.
/// </summary>
[TestClass]
[DoNotParallelize]
public class FlipRoomWaterEffectTests
{
    private const int PoolDepth = 1024;
    private const ushort Movement = 0x2000;
    private const ushort Glow = 0x4000;

    private static readonly RectangleInt2 s_surface = new(1, 1, 4, 4);

    [TestMethod]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheFlipRoomAboveAPoolThatTheFlipMapFills_HasTheEffectsOfAPoolThatIsFull(TRVersion.Game version)
    {
        HallEffects filled = Compile(version, poolIsWater: false, flippedPoolIsWater: true).Flipped;
        HallEffects full = Compile(version, poolIsWater: true, flippedPoolIsWater: true).Base;

        Assert.IsTrue(full.Reflecting > 0, "The hall above a full pool has no reflection.");
        Assert.IsTrue(full.Moving > 0, "The surface of a full pool does not move.");
        Assert.AreEqual(full, filled);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheFlipRoomAboveAPoolThatTheFlipMapEmpties_HasNoWaterEffects(TRVersion.Game version)
    {
        (HallEffects hall, HallEffects flippedHall) = Compile(version, poolIsWater: true, flippedPoolIsWater: false);

        Assert.IsTrue(hall.Reflecting > 0, "The hall above the full pool has no reflection.");
        Assert.AreEqual(0, flippedHall.Reflecting, "The hall above the empty pool reflects water.");
        Assert.AreEqual(0, flippedHall.Moving, "The empty pool has a moving surface.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, true)]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TombEngine, false)]
    public void AFlipRoomOfAnotherGroupCounts_OnlyWhereTheEngineFlipsAllGroupsTogether(TRVersion.Game version, bool flipsTogether)
    {
        HallEffects flippedHall = Compile(version, poolIsWater: false, flippedPoolIsWater: true, poolGroup: 2).Flipped;

        Assert.AreEqual(flipsTogether, flippedHall.Reflecting > 0);
    }

    // Compiles a dry hall with the reflection effect above a pool, each with a flip room, and reads the effects of the hall and of its flip room.
    private static (HallEffects Base, HallEffects Flipped) Compile(TRVersion.Game version, bool poolIsWater, bool flippedPoolIsWater, short poolGroup = 1)
    {
        Room? hall = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder upper = builder.AddRoom("Hall", 8, 8);
            RoomBuilder lower = builder.AddRoom("Pool", 6, 6, new VectorInt3(0, -PoolDepth, 0), ceiling: PoolDepth);

            hall = upper.Room;
            hall.Properties.LightEffect = RoomLightEffect.Reflection;
            hall.Properties.LightEffectStrength = 2;
            lower.Room.Properties.LightEffectStrength = 3;

            Room flippedPool = builder.AddFlipRoom(lower.Room, poolGroup).Room;
            builder.AddFlipRoom(hall, 1);
            upper.Portal(s_surface, PortalDirection.Floor, lower.Room);

            // The surface of the water is drawn, so that it has corners that can move.
            foreach (PortalInstance portal in hall.Portals.Concat(hall.AlternateRoom.Portals))
                portal.Opacity = PortalOpacity.TraversableFaces;

            lower.Room.Properties.Type = poolIsWater ? RoomType.Water : RoomType.Normal;
            flippedPool.Properties.Type = flippedPoolIsWater ? RoomType.Water : RoomType.Normal;
        }, version);

        var results = new List<(HallEffects, HallEffects)>(1);

        CompiledLevel.Compile(level, compiler =>
        {
            results.Add((Read(compiler, hall!), Read(compiler, hall!.AlternateRoom)));
            return string.Empty;
        });

        return results.Single();
    }

    private static HallEffects Read(LevelCompiler compiler, Room room)
    {
        object rooms = CompilerStateText.RequiredField(compiler, "_tempRooms");

        if (rooms is Dictionary<Room, TombEngineRoom> tombEngineRooms)
        {
            TombEngineRoom compiled = tombEngineRooms[room];
            return new HallEffects(compiled.Vertices.Count(vertex => vertex.Glow != 0), compiled.Vertices.Count(vertex => vertex.Move != 0), compiled.WaterScheme);
        }

        tr_room classic = ((Dictionary<Room, tr_room>)rooms)[room];
        return new HallEffects(classic.Vertices.Count(vertex => (vertex.Attributes & Glow) != 0), classic.Vertices.Count(vertex => (vertex.Attributes & Movement) != 0),
            classic.WaterScheme);
    }

    /// <summary>The water effects of a compiled hall: how many of its vertices reflect and move, and its water scheme.</summary>
    private sealed record HallEffects(int Reflecting, int Moving, int WaterScheme);
}
