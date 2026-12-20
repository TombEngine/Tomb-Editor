using TombLib.LevelData;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests.LevelData.Compilers;

[TestClass]
public class NgEngineLibraryTests
{
    [TestMethod]
    public void TheCommunityEditionAlwaysReadsPluginTriggers_AndTrngFromVersion13On()
    {
        Assert.IsTrue(NgEngineLibrary.SupportsPlugins(TRVersion.Game.TRNGCE, new Version(1, 0)), "The community edition numbers its versions in its own way.");
        Assert.IsFalse(NgEngineLibrary.SupportsPlugins(TRVersion.Game.TRNG, new Version(1, 2, 2, 7)));
        Assert.IsTrue(NgEngineLibrary.SupportsPlugins(TRVersion.Game.TRNG, new Version(NgEngineLibrary.FallbackVersion)));
    }

    [TestMethod]
    public void EachNgEngineHasItsOwnLibrary()
        => Assert.AreNotEqual(NgEngineLibrary.FileName(TRVersion.Game.TRNG), NgEngineLibrary.FileName(TRVersion.Game.TRNGCE));
}
