using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>The specs of the engines as a whole: each engine has one, and it is its own.</summary>
[TestClass]
public class EngineSpecTests
{
    [TestMethod]
    public void EveryEngineHasASpecOfItsOwn()
    {
        foreach (TRVersion.Game game in Enum.GetValues<TRVersion.Game>())
            Assert.AreEqual(game, EngineSpec.Of(game).Version);
    }

    [TestMethod]
    public void ANumberThatNamesNoEngineHasNoSpec()
        => Assert.ThrowsException<ArgumentOutOfRangeException>(static () => EngineSpec.Of((TRVersion.Game)99));

    [TestMethod]
    public void TheLevelSettingsAnswerForTheirGameVersion()
        => Assert.AreSame(EngineSpec.Of(TRVersion.Game.TR3X), new LevelSettings { GameVersion = TRVersion.Game.TR3X }.Engine);
}
