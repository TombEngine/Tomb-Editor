using TombEditor.Commands;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands;

/// <summary>The names of engines in the messages of the commands.</summary>
[TestClass]
public class EngineNamesTests
{
    [TestMethod]
    public void TheNamesAreJoinedAsInASentence()
    {
        Assert.AreEqual("", EngineNames.Where(static _ => false));
        Assert.AreEqual("Tomb Engine", EngineNames.Where(static engine => engine.Objects.HasPortalMirror));
        Assert.AreEqual("TRNG and TRNG Community Edition", EngineNames.Where(static engine => engine.Cameras.HasGlideOut));
        Assert.AreEqual("TR4, TRNG and TRNG Community Edition", EngineNames.Where(static engine => engine.Version is TRVersion.Game.TR4 or TRVersion.Game.TRNG or TRVersion.Game.TRNGCE));
    }
}
