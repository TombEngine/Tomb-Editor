using TombLib.LevelData;
using TombLib.LevelData.FlipMaps;

namespace TombLib.Tests.LevelData.FlipMaps;

[TestClass]
public class FlipGroupLimitsTests
{
    [TestMethod]
    public void TheHighestFlipGroupFollowsTheGameVersion()
    {
        Assert.AreEqual(254, FlipGroupLimits.MaxGroup(new LevelSettings { GameVersion = TRVersion.Game.TombEngine }));
        Assert.AreEqual(14, FlipGroupLimits.MaxGroup(new LevelSettings { GameVersion = TRVersion.Game.TR4 }));
        Assert.AreEqual(14, FlipGroupLimits.MaxGroup(new LevelSettings { GameVersion = TRVersion.Game.TR1X }));
        Assert.AreEqual(9, FlipGroupLimits.MaxGroup(new LevelSettings { GameVersion = TRVersion.Game.TR1X, TrxUseAlternateGroups = true }));
    }
}
