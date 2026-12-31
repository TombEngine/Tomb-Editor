using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>Which options of the level settings each engine uses.</summary>
[TestClass]
public class OptionRulesTests
{
    [TestMethod]
    public void TheOptionsOfTheLevelSettingsWindowAreUsedByTheGameVersionsThatShowThem()
    {
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TRNG).Options.IsUsed(LevelOption.QuickStart), "TRNG is TR4 natively.");
        Assert.IsFalse(EngineSpec.Of(TRVersion.Game.TR5).Options.IsUsed(LevelOption.QuickStart));
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TombEngine).Options.IsUsed(LevelOption.CompressTextures));
        Assert.IsFalse(EngineSpec.Of(TRVersion.Game.TombEngine).Options.IsUsed(LevelOption.AggressiveFloordataPacking));
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TR1X).Options.IsUsed(LevelOption.Dither16BitTextures), "TRX dithers although TR1 does not.");
        Assert.IsFalse(EngineSpec.Of(TRVersion.Game.TR1).Options.IsUsed(LevelOption.Dither16BitTextures));
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TR3X).Options.IsUsed(LevelOption.TrxUseAlternateGroups));
        Assert.IsFalse(EngineSpec.Of(TRVersion.Game.TombEngine).Options.IsUsed(LevelOption.Tr5WeatherType));
    }

    [TestMethod]
    public void TombEngineDoesNotUseTheClassicPackingOptions()
    {
        IReadOnlyList<LevelOption> unused = EngineSpec.Of(TRVersion.Game.TombEngine).Options.Unused;

        CollectionAssert.IsSubsetOf(new[] { LevelOption.AggressiveTexturePacking, LevelOption.AggressiveFloordataPacking, LevelOption.RemapAnimatedTextures, LevelOption.RearrangeVerticalRooms }, unused.ToArray());
        CollectionAssert.DoesNotContain(unused.ToArray(), LevelOption.CompressTextures);
    }
}
