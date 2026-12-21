using TombLib.LevelData;
using TombLib.LevelData.RoomEnvironment;

namespace TombLib.Tests.LevelData.RoomEnvironment;

/// <summary>
/// What the environment of a room holds in each game version, as the room options panel offers it and <c>rooms.edit</c> checks it, and the tags of a room as the panel stores them.
/// </summary>
[TestClass]
public class RoomEnvironmentSupportTests
{
    [TestMethod]
    public void QuicksandIsFromTr3AndRainAndSnowAreTrngOnly()
    {
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water }, RoomEnvironmentSupport.TypesOf(TRVersion.Game.TR2).ToArray());
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water }, RoomEnvironmentSupport.TypesOf(TRVersion.Game.TR4).ToArray());
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water, RoomType.Quicksand }, RoomEnvironmentSupport.TypesOf(TRVersion.Game.TR3).ToArray());
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water, RoomType.Quicksand }, RoomEnvironmentSupport.TypesOf(TRVersion.Game.TombEngine).ToArray());
        CollectionAssert.AreEqual(new[] { RoomType.Normal, RoomType.Water, RoomType.Quicksand }, RoomEnvironmentSupport.TypesOf(TRVersion.Game.TR1X).ToArray());
        CollectionAssert.AreEqual(
            new[] { RoomType.Normal, RoomType.Water, RoomType.Quicksand, RoomType.Rain, RoomType.Snow },
            RoomEnvironmentSupport.TypesOf(TRVersion.Game.TRNG).ToArray());
    }

    [TestMethod]
    public void OnlyRainAndSnowOfTrngHaveAStrength()
    {
        Assert.AreEqual(RoomEnvironmentSupport.MaxWeatherStrength, RoomEnvironmentSupport.MaxTypeStrength(RoomType.Rain, TRVersion.Game.TRNG));
        Assert.AreEqual(RoomEnvironmentSupport.MaxWeatherStrength, RoomEnvironmentSupport.MaxTypeStrength(RoomType.Snow, TRVersion.Game.TRNG));
        Assert.AreEqual(0, RoomEnvironmentSupport.MaxTypeStrength(RoomType.Water, TRVersion.Game.TRNG));
        Assert.AreEqual(0, RoomEnvironmentSupport.MaxTypeStrength(RoomType.Rain, TRVersion.Game.TombEngine));
    }

    [TestMethod]
    public void TheLightEffectIsFromTr2AndTheReverbFromTr3()
    {
        Assert.IsFalse(RoomEnvironmentSupport.HasLightEffect(TRVersion.Game.TR1));
        Assert.IsTrue(RoomEnvironmentSupport.HasLightEffect(TRVersion.Game.TR2));
        Assert.IsFalse(RoomEnvironmentSupport.HasReverb(TRVersion.Game.TR2));
        Assert.IsTrue(RoomEnvironmentSupport.HasReverb(TRVersion.Game.TR3));
        Assert.IsTrue(RoomEnvironmentSupport.HasReverb(TRVersion.Game.TombEngine));
    }

    [TestMethod]
    public void ATr4LevelWithTheExtraReverbPresetsHasMoreOfThem()
    {
        Assert.AreEqual(5, RoomEnvironmentSupport.ReverbCount(new LevelSettings { GameVersion = TRVersion.Game.TR4 }));
        Assert.AreEqual(StringEnums.ExtraReverberationTypes.Count, RoomEnvironmentSupport.ReverbCount(new LevelSettings { GameVersion = TRVersion.Game.TR4, GameEnableExtraReverbPresets = true }));
        Assert.AreEqual(5, RoomEnvironmentSupport.ReverbCount(new LevelSettings { GameVersion = TRVersion.Game.TombEngine, GameEnableExtraReverbPresets = true }));
    }

    [TestMethod]
    public void TagsAreTheWordsOfTheText_InLowerCase_AndATagWithASpaceIsInvalid()
    {
        CollectionAssert.AreEqual(new[] { "dark", "cave" }, RoomTags.Parse("  Dark\tCAVE ").ToArray());
        Assert.AreEqual(0, RoomTags.Parse(null).Count);
        Assert.IsNull(RoomTags.FindInvalid(["dark", "cave"]));
        Assert.AreEqual("two words", RoomTags.FindInvalid(["dark", "two words"]));
        Assert.AreEqual(string.Empty, RoomTags.FindInvalid(["dark", null]));
        Assert.AreEqual(string.Empty, RoomTags.FindInvalid([""]));
    }
}
