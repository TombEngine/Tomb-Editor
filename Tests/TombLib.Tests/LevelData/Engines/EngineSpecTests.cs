using System.Globalization;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;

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

        CollectionAssert.AreEqual(TRVersion.AllVersions, EngineSpec.All.Select(static engine => engine.Version).ToList());
        CollectionAssert.AllItemsAreUnique(EngineSpec.All.Select(static engine => engine.Name).ToList(), "An engine that builds on another one has a name of its own.");
    }

    [TestMethod]
    public void ANumberThatNamesNoEngineHasNoSpec()
        => Assert.ThrowsException<ArgumentOutOfRangeException>(static () => EngineSpec.Of((TRVersion.Game)99));

    [TestMethod]
    public void AVersionFromAFileHasTheSpecOfItsEngine_AndANumberThatNamesNoneHasOneToo()
    {
        foreach (TRVersion.Game game in Enum.GetValues<TRVersion.Game>())
            Assert.AreSame(EngineSpec.Of(game), EngineSpec.OfOrUnknown(game));

        foreach (int number in new[] { -1, 0, 7, 99 })
        {
            var settings = new LevelSettings { GameVersion = (TRVersion.Game)number };

            Assert.AreEqual(settings.GameVersion, settings.Engine.Version, "The spec keeps the number, by which the catalogs are asked.");
            Assert.AreEqual(number.ToString(CultureInfo.InvariantCulture), settings.Engine.Name);
            Assert.IsTrue(settings.Engine.Rooms.HasLightEffect);
            Assert.IsTrue(settings.Engine.Rooms.HasSkyAndOutsideInRoomPanel);
            Assert.IsTrue(settings.Engine.Sectors.HasClimbing);
            Assert.IsTrue(settings.Engine.Lara.CanCrawl);
            Assert.IsFalse(settings.Engine.Sectors.HasTriangles);
            Assert.IsFalse(settings.Engine.Lights.HasColor);
        }
    }

    [TestMethod]
    public void TrxReadsTheLevelFileOfTheGameThatItExtends_AndEveryOtherEngineItsOwn()
    {
        foreach (EngineSpec engine in EngineSpec.All)
            Assert.AreSame(engine.Version.IsTRX() ? EngineSpec.Of(engine.Version.Native()) : engine, engine.LevelFileEngine, engine.Name);

        EngineSpec unknown = EngineSpec.OfOrUnknown((TRVersion.Game)99);
        Assert.AreSame(unknown, unknown.LevelFileEngine);
    }

    [TestMethod]
    public void TheOptionForTheFontAndTheSkyIsUsed_WhereALevelHasOneOfTheirTextures()
    {
        foreach (EngineSpec engine in EngineSpec.All)
            Assert.AreEqual(engine.Textures.HasFontTexture || engine.Textures.HasSkyTexture, engine.Options.IsUsed(LevelOption.FontAndSky), engine.Name);
    }

    [TestMethod]
    public void TheLevelSettingsAnswerForTheirGameVersion()
        => Assert.AreSame(EngineSpec.Of(TRVersion.Game.TR3X), new LevelSettings { GameVersion = TRVersion.Game.TR3X }.Engine);
}
