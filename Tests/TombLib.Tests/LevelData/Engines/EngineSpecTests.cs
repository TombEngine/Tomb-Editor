using System.Globalization;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;
using TombLib.Utils;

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

            // These are facts of the original program of TR1.
            Assert.IsNull(settings.Engine.Objects.MaxStaticSlot);
            Assert.IsFalse(settings.Engine.Objects.NeedsLightForSpritePickups);
            Assert.IsNull(settings.Engine.Triggers.HarmlessFlipEffects);
            Assert.IsFalse(settings.Engine.Triggers.NeedsFlipForEffects);
            Assert.IsFalse(settings.Engine.Triggers.FinishesToNextLevelOnly);
            Assert.AreEqual(DistanceFogFormula.FadesByDepth, settings.Engine.Fog.DistanceFormula);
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
    public void ABlendModeIsChosenByItsPlaceInTheLists()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            foreach (bool? extra in new bool?[] { null, false, true })
                AssertPlaces(engine.Textures.BlendModes(new LevelSettings { GameVersion = engine.Version, GameEnableExtraBlendingModes = extra }), engine);

            AssertPlaces(engine.Textures.WadBlendModes, engine);
        }

        // The windows keep the place in the list, and these two methods turn it into a blend mode and back.
        static void AssertPlaces(IReadOnlyList<BlendMode> modes, EngineSpec engine)
        {
            for (int place = 0; place < modes.Count; place++)
            {
                Assert.AreEqual(modes[place], TextureExtensions.ToBlendMode(place), engine.Name);
                Assert.AreEqual(place, modes[place].ToUserIndex(), engine.Name);
            }
        }
    }

    [TestMethod]
    public void RulesThatDescribeTheSameThingAgree()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            Assert.AreNotEqual(engine.Wads.HasVertexColors, engine.Wads.HasMeshLightingTypes, engine.Name);
            Assert.AreEqual(engine.Objects.HasVolumes, engine.Triggers.TargetTypes.Contains(TriggerTargetType.VolumeEvent), engine.Name);
            Assert.AreEqual(engine.Objects.HasVolumes, engine.Triggers.TargetTypes.Contains(TriggerTargetType.GlobalEvent), engine.Name);
        }
    }

    [TestMethod]
    public void TheLevelSettingsAnswerForTheirGameVersion()
        => Assert.AreSame(EngineSpec.Of(TRVersion.Game.TR3X), new LevelSettings { GameVersion = TRVersion.Game.TR3X }.Engine);
}
