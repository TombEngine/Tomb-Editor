using TombLib.LevelData;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests.LevelData.Compilers;

[TestClass]
public class NgHeaderVersionTests
{
    [TestMethod]
    public void TheCommunityEditionHasAFixedTrngVersionThatReadsPluginTriggers()
    {
        string? header = NgHeaderVersion.Fixed(TRVersion.Game.TRNGCE);

        Assert.IsNotNull(header);
        Assert.AreEqual("1.3.0.7", header, "The engine reads the header as a TRNG version, not as the version of TRNGCE.dll.");
        Assert.IsTrue(NgHeaderVersion.SupportsPlugins(new Version(header)));
    }

    [TestMethod]
    public void TrngReadsItsVersionFromTheGameFolder()
        => Assert.IsNull(NgHeaderVersion.Fixed(TRVersion.Game.TRNG));

    [TestMethod]
    public void TrngReadsPluginTriggersFromVersion13On()
    {
        Assert.IsFalse(NgHeaderVersion.SupportsPlugins(new Version(1, 2, 2, 7)));
        Assert.IsTrue(NgHeaderVersion.SupportsPlugins(new Version(1, 3, 0, 0)));
        Assert.IsTrue(NgHeaderVersion.SupportsPlugins(new Version(NgHeaderVersion.TrngFallback)));
    }
}
