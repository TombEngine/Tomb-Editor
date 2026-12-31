using TestSupport;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The warnings about the rooms of a TRNG level that the engine has no place for.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class TrngRoomLimitTests
{
    private const int MaxRooms = 512;

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void MoreRoomsThanTheEngineHasPlacesFor_AreAWarning(TRVersion.Game version)
    {
        IReadOnlyList<string> warnings = WarningsAboutRooms(version, MaxRooms + 1);

        Assert.AreEqual(2, warnings.Count, string.Join(" ", warnings));
        StringAssert.Contains(warnings[0], "Level has 513 rooms");
        StringAssert.Contains(warnings[0], "has room for 512");
        StringAssert.Contains(warnings[1], "Level has 1 rooms in slots above 511, the first of them is 'Room 512'");
    }

    [TestMethod]
    public void AsManyRoomsAsTheEngineHasPlacesFor_AreNoWarning()
        => Assert.AreEqual(0, WarningsAboutRooms(TRVersion.Game.TRNG, MaxRooms).Count);

    [TestMethod]
    public void ARoomInAHighSlotOfASmallLevel_IsAWarning()
    {
        IReadOnlyList<string> warnings = WarningsAboutRooms(TRVersion.Game.TRNG, 2, static level => (level.Rooms[1], level.Rooms[600]) = (null, level.Rooms[1]));

        StringAssert.Contains(warnings.Single(), "rooms in slots above 511, the first of them is 'Room 1'");
    }

    [TestMethod]
    public void AnEngineWithMoreRoom_HasNoWarning()
        => Assert.AreEqual(0, WarningsAboutRooms(TRVersion.Game.TR4, MaxRooms + 1).Count);

    private static IReadOnlyList<string> WarningsAboutRooms(TRVersion.Game version, int count, Action<Level>? change = null)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Room 0", 3, 3), version);

        for (int i = 1; i < count; i++)
            _ = level.AssignRoomToFree(new Room(level, 3, 3, level.Settings.DefaultAmbientLight, "Room " + i));

        change?.Invoke(level);

        return [.. CompiledLevel.Compile(level, static _ => string.Empty).Warnings.Where(static text => text.Contains(" rooms", StringComparison.Ordinal))];
    }
}
