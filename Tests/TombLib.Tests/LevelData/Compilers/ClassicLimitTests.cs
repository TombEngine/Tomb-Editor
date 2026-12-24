using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The warnings about a level that has more of something than the tables of its engine hold. What just fits has no warning.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class ClassicLimitTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 256)]
    [DataRow(TRVersion.Game.TR2, 256)]
    [DataRow(TRVersion.Game.TR3, 256)]
    [DataRow(TRVersion.Game.TR4, 256)]
    [DataRow(TRVersion.Game.TR5, 256)]
    [DataRow(TRVersion.Game.TRNG, 1024)]
    [DataRow(TRVersion.Game.TRNGCE, 1024)]
    public void MoreMoveablesThanTheEngineHasPlacesFor_AreAWarning(TRVersion.Game version, int places)
    {
        string expected = $"Level has more than {places} moveables";

        Assert.IsFalse(WarningsWithMoveables(version, places).Any(text => text.Contains(expected, StringComparison.Ordinal)), "They just fit.");
        Assert.IsTrue(WarningsWithMoveables(version, places + 1).Any(text => text.Contains(expected, StringComparison.Ordinal)), "One is too many.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    public void AsManyMoveablesAsSavedGamesTake_AreNoWarning(TRVersion.Game version)
    {
        Assert.AreEqual(0, WarningsWithMoveables(version, 256).Count);
        Assert.IsTrue(WarningsWithMoveables(version, 257).Any(static text => text.Contains("Moveable count is beyond 256", StringComparison.Ordinal)));
    }

    private static IReadOnlyList<string> WarningsWithMoveables(TRVersion.Game version, int count)
    {
        // Lara is one of them.
        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder room = builder.AddRoom("Room", 4, 4);

            for (int i = 1; i < count; i++)
                room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(CompileLevels.SecondMoveableId), Position = new Vector3(1536.0f, 0.0f, 1536.0f) });
        }, version);

        return WarningsAbout(level, " moveables. ", "Moveable count");
    }

    private static IReadOnlyList<string> WarningsAbout(Level level, params string[] words)
        => [.. CompiledLevel.Compile(level, static _ => string.Empty).Warnings.Where(text => words.Any(word => text.Contains(word, StringComparison.Ordinal)))];
}
