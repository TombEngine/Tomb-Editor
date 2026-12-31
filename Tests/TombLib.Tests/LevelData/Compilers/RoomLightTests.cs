using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The lights of a room in the level files of the classic engines, and the warning when a room has more of them than the engine takes.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public class RoomLightTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    public void AStrongLight_DoesNotTurnNegative_WhereTheEngineReadsASignedWord(TRVersion.Game version)
    {
        Assert.AreEqual(4 * 8191, IntensityOf(version, 4.0f));
        Assert.AreEqual(short.MaxValue, IntensityOf(version, 5.0f));
        Assert.AreEqual(short.MaxValue, IntensityOf(version, 128.0f));
    }

    [TestMethod]
    public void AStrongLightInTr3_KeepsItsIntensity()
    {
        // Its file has 32 bits for it.
        Assert.AreEqual(5 * 8191, IntensityOf(TRVersion.Game.TR3, 5.0f));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void EffectLightsWithTheDynamicOption_DoNotCountForTheLimit_BecauseTheLevelFileHasNone(TRVersion.Game version)
    {
        int limit = new LevelSettings { GameVersion = version }.Engine.LimitOf(Limit.RoomLightCount);

        Assert.AreEqual(0, LightWarnings(version, points: limit, effects: 3).Count);
        Assert.AreEqual(1, LightWarnings(version, points: limit + 1, effects: 3).Count(text => text.Contains($"count is {limit + 1})", StringComparison.Ordinal)));
    }

    private static int IntensityOf(TRVersion.Game version, float intensity)
    {
        Room? room = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder hall = builder.AddRoom("Hall", 4, 4);
            room = hall.Room;
            AddLights(hall, LightType.Point, 1, intensity);
        }, version);

        return CompiledRooms.Of(level).Classic(room!).Lights.Single().Intensity;
    }

    private static IReadOnlyList<string> LightWarnings(TRVersion.Game version, int points, int effects)
    {
        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder hall = builder.AddRoom("Hall", 4, 4);
            AddLights(hall, LightType.Point, points, 1.0f);
            AddLights(hall, LightType.Effect, effects, 1.0f);
        }, version);

        return [.. CompiledLevel.Compile(level, static _ => string.Empty).Warnings.Where(static text => text.Contains("dynamic lights", StringComparison.Ordinal))];
    }

    private static void AddLights(RoomBuilder room, LightType type, int count, float intensity)
    {
        for (int i = 0; i < count; i++)
            room.Add(new LightInstance(type) { Position = new Vector3(1536.0f, 512.0f, 1536.0f), Intensity = intensity, IsDynamicallyUsed = true });
    }
}
