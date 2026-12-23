using TombLib.LevelData;
using TombLib.LevelData.LevelOptions;

namespace TombLib.Tests.LevelData.LevelOptions;

[TestClass]
public class LevelOptionSupportTests
{
    [TestMethod]
    public void TheOptionsOfTheLevelSettingsWindowAreUsedByTheGameVersionsThatShowThem()
    {
        Assert.IsTrue(LevelOptionSupport.IsUsed(LevelOption.QuickStart, TRVersion.Game.TRNG), "TRNG is TR4 natively.");
        Assert.IsFalse(LevelOptionSupport.IsUsed(LevelOption.QuickStart, TRVersion.Game.TR5));
        Assert.IsTrue(LevelOptionSupport.IsUsed(LevelOption.CompressTextures, TRVersion.Game.TombEngine));
        Assert.IsFalse(LevelOptionSupport.IsUsed(LevelOption.AggressiveFloordataPacking, TRVersion.Game.TombEngine));
        Assert.IsTrue(LevelOptionSupport.IsUsed(LevelOption.Dither16BitTextures, TRVersion.Game.TR1X), "TRX dithers although TR1 does not.");
        Assert.IsFalse(LevelOptionSupport.IsUsed(LevelOption.Dither16BitTextures, TRVersion.Game.TR1));
        Assert.IsTrue(LevelOptionSupport.IsUsed(LevelOption.TrxUseAlternateGroups, TRVersion.Game.TR3X));
        Assert.IsFalse(LevelOptionSupport.IsUsed(LevelOption.Tr5WeatherType, TRVersion.Game.TombEngine));
    }

    [TestMethod]
    public void TombEngineDoesNotUseTheClassicPackingOptions()
    {
        IReadOnlyList<LevelOption> unused = LevelOptionSupport.UnusedIn(TRVersion.Game.TombEngine);

        CollectionAssert.IsSubsetOf(new[] { LevelOption.AggressiveTexturePacking, LevelOption.AggressiveFloordataPacking, LevelOption.RemapAnimatedTextures, LevelOption.RearrangeVerticalRooms }, unused.ToArray());
        CollectionAssert.DoesNotContain(unused.ToArray(), LevelOption.CompressTextures);
    }
}
