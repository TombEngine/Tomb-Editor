using System.Collections;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>What the classic compiler makes of values that a level has from another engine, where the editor does not offer them for the engine it is built for.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class LeftoverValuesTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void AQuicksandRoomOfAnEngineWithoutQuicksand_HasNoFlagAndAWarning(TRVersion.Game version)
    {
        (int plain, _) = RoomOf(version, RoomType.Normal);
        (int quicksand, IReadOnlyList<string> warnings) = RoomOf(version, RoomType.Quicksand);

        Assert.AreEqual(plain, quicksand);
        StringAssert.Contains(warnings.Single(static text => text.Contains("quicksand", StringComparison.Ordinal)), $"'Pit' is a quicksand room, but {version} has no quicksand");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, 0x80)]
    [DataRow(TRVersion.Game.TR1X, 0x80)]
    [DataRow(TRVersion.Game.TR2X, 0x80)]
    [DataRow(TRVersion.Game.TR3X, 0x80)]
    [DataRow(TRVersion.Game.TRNG, 0x04)]
    [DataRow(TRVersion.Game.TRNGCE, 0x04)]
    public void AQuicksandRoomOfAnEngineWithQuicksand_KeepsItsFlag(TRVersion.Game version, int flag)
    {
        (int plain, _) = RoomOf(version, RoomType.Normal);
        (int quicksand, IReadOnlyList<string> warnings) = RoomOf(version, RoomType.Quicksand);

        Assert.AreEqual(plain | flag, quicksand);
        Assert.IsFalse(warnings.Any(static text => text.Contains("quicksand", StringComparison.Ordinal)));
    }

    private static (int Flags, IReadOnlyList<string> Warnings) RoomOf(TRVersion.Game version, RoomType type)
    {
        Level level = CompileLevels.Build(builder => builder.AddRoom("Pit", 4, 4).Room.Properties.Type = type, version);
        CompiledLevel compiled = CompiledLevel.Compile(level, static compiler => TheRoom(compiler).Flags.ToString());

        return (int.Parse(compiled.State), compiled.Warnings);
    }

    private static tr_room TheRoom(LevelCompiler compiler)
        => ((IDictionary)CompilerStateText.RequiredField(compiler, "_tempRooms")).Values.Cast<tr_room>().Single();
}
