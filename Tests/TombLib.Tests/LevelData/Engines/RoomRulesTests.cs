using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>
/// What a room holds in each engine, as the room options panel offers it and the commands check it.
/// </summary>
[TestClass]
public class RoomRulesTests
{
    [TestMethod]
    public void QuicksandIsFromTr3AndRainAndSnowAreTrngOnly()
    {
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water }, EngineSpec.Of(TRVersion.Game.TR2).Rooms.Types.ToArray());
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water }, EngineSpec.Of(TRVersion.Game.TR4).Rooms.Types.ToArray());
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water, RoomType.Quicksand }, EngineSpec.Of(TRVersion.Game.TR3).Rooms.Types.ToArray());
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water, RoomType.Quicksand }, EngineSpec.Of(TRVersion.Game.TombEngine).Rooms.Types.ToArray());
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water, RoomType.Quicksand }, EngineSpec.Of(TRVersion.Game.TR1X).Rooms.Types.ToArray());
        CollectionAssert.AreEqual(
            new[] { RoomType.Normal, RoomType.Water, RoomType.Quicksand, RoomType.Rain, RoomType.Snow },
            EngineSpec.Of(TRVersion.Game.TRNG).Rooms.Types.ToArray());
    }

    [TestMethod]
    public void OnlyRainAndSnowOfTrngHaveAStrength()
    {
        Assert.AreEqual(RoomRules.MaxWeatherStrength, EngineSpec.Of(TRVersion.Game.TRNG).Rooms.MaxTypeStrength(RoomType.Rain));
        Assert.AreEqual(RoomRules.MaxWeatherStrength, EngineSpec.Of(TRVersion.Game.TRNG).Rooms.MaxTypeStrength(RoomType.Snow));
        Assert.AreEqual(0, EngineSpec.Of(TRVersion.Game.TRNG).Rooms.MaxTypeStrength(RoomType.Water));
        Assert.AreEqual(0, EngineSpec.Of(TRVersion.Game.TombEngine).Rooms.MaxTypeStrength(RoomType.Rain));
    }

    [TestMethod]
    public void TheLightEffectIsFromTr2AndTheReverbFromTr3()
    {
        Assert.IsFalse(EngineSpec.Of(TRVersion.Game.TR1).Rooms.HasLightEffect);
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TR2).Rooms.HasLightEffect);
        Assert.IsFalse(EngineSpec.Of(TRVersion.Game.TR2).Rooms.HasReverb);
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TR3).Rooms.HasReverb);
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TombEngine).Rooms.HasReverb);
    }

    [TestMethod]
    public void ATr4LevelWithTheExtraReverbPresetsHasMoreOfThem()
    {
        Assert.AreEqual(5, ReverbCount(new LevelSettings { GameVersion = TRVersion.Game.TR4 }));
        Assert.AreEqual(StringEnums.ExtraReverberationTypes.Count, ReverbCount(new LevelSettings { GameVersion = TRVersion.Game.TR4, GameEnableExtraReverbPresets = true }));
        Assert.AreEqual(5, ReverbCount(new LevelSettings { GameVersion = TRVersion.Game.TombEngine, GameEnableExtraReverbPresets = true }));
    }

    [TestMethod]
    public void TheHighestFlipGroupFollowsTheGameVersion()
    {
        Assert.AreEqual(254, MaxFlipGroup(new LevelSettings { GameVersion = TRVersion.Game.TombEngine }));
        Assert.AreEqual(9, MaxFlipGroup(new LevelSettings { GameVersion = TRVersion.Game.TR4 }));
        Assert.AreEqual(0, MaxFlipGroup(new LevelSettings { GameVersion = TRVersion.Game.TR1 }), "All rooms flip together.");
        Assert.AreEqual(0, MaxFlipGroup(new LevelSettings { GameVersion = TRVersion.Game.TR2 }));
        Assert.AreEqual(0, MaxFlipGroup(new LevelSettings { GameVersion = TRVersion.Game.TR3 }));
        Assert.AreEqual(14, MaxFlipGroup(new LevelSettings { GameVersion = TRVersion.Game.TRNG }));
        Assert.AreEqual(9, MaxFlipGroup(new LevelSettings { GameVersion = TRVersion.Game.TR1X }));
        Assert.AreEqual(9, MaxFlipGroup(new LevelSettings { GameVersion = TRVersion.Game.TR2X }));
        Assert.AreEqual(9, MaxFlipGroup(new LevelSettings { GameVersion = TRVersion.Game.TR3X, TrxUseAlternateGroups = true }));
    }

    private static int ReverbCount(LevelSettings settings)
        => settings.Engine.Rooms.ReverbCount(settings);

    private static int MaxFlipGroup(LevelSettings settings)
        => settings.Engine.Rooms.MaxFlipGroup(settings);
}
