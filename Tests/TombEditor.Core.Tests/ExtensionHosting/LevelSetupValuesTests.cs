using System.Numerics;
using System.Text.Json;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The settings of a level that extensions read and change.
/// </summary>
[TestClass]
public sealed class LevelSetupValuesTests
{
    private static readonly JsonSerializerOptions s_withFields = new() { IncludeFields = true };

    [TestMethod]
    public void WhatWasReadCanBeWrittenToAnotherLevelOfTheEngine()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            LevelSettings settings = CreateChanged(engine);
            LevelSetup setup = LevelSetupValues.Read(settings);
            var other = new LevelSettings { GameVersion = engine.Version };

            Assert.AreNotEqual(Describe(setup), Describe(LevelSetupValues.Read(other)), engine.Name);

            LevelSetupValues.Write(setup, other);

            Assert.AreEqual(Describe(setup), Describe(LevelSetupValues.Read(other)), engine.Name);
        }
    }

    [TestMethod]
    public void AChangeWithoutValuesChangesNothing()
    {
        foreach (EngineSpec engine in EngineSpec.All)
        {
            LevelSettings settings = CreateChanged(engine);
            string before = Describe(LevelSetupValues.Read(settings));

            LevelSetupValues.Write(new LevelSetup(), settings);

            Assert.AreEqual(before, Describe(LevelSetupValues.Read(settings)), engine.Name);
        }
    }

    [TestMethod]
    public void ANewMovementHasTheValuesOfTheEngines()
        => Assert.AreEqual(MovementProfile.Default, LevelSetupValues.GetProfile(new LevelMovement()));

    [TestMethod]
    public void OnlyTheSettingsOfTheEngineAreShown()
    {
        LevelSetup classic = LevelSetupValues.Read(new LevelSettings { GameVersion = TRVersion.Game.TR4 });
        LevelSetup lua = LevelSetupValues.Read(new LevelSettings { GameVersion = TRVersion.Game.TombEngine });
        LevelSetup last = LevelSetupValues.Read(new LevelSettings { GameVersion = TRVersion.Game.TR5 });

        Assert.AreEqual("TR4", classic.Engine);
        Assert.IsNotNull(classic.DithersTextures);
        Assert.IsNull(classic.CompressesTextures);
        Assert.IsNull(classic.LuaScript);
        Assert.IsNull(classic.LaraType);
        Assert.IsNotNull(lua.CompressesTextures);
        Assert.IsNotNull(lua.LuaScript);
        Assert.IsNull(lua.DithersTextures);
        Assert.AreEqual((LevelLaraType.Normal, LevelWeather.Normal), (last.LaraType, last.Weather));
    }

    [TestMethod]
    public void APathHasItsVariablesAndItsMeaning()
    {
        string folder = Path.Combine(Path.GetTempPath(), "Some level");
        var settings = new LevelSettings { GameVersion = TRVersion.Game.TR4, LevelFilePath = Path.Combine(folder, "Cave.prj2"), GameDirectory = "$(LevelDirectory)/Game" };
        LevelSetup setup = LevelSetupValues.Read(settings);

        Assert.AreEqual(new LevelPath("$(LevelDirectory)/Game") { FullPath = Path.Combine(folder, "Game") }, setup.GameDirectory);
        Assert.AreEqual(new LevelPath(string.Empty), setup.Font, "The font of the editor.");
    }

    // No engine has every option on from the start, so turning each one round differs everywhere.
    private static LevelSettings CreateChanged(EngineSpec engine)
    {
        var settings = new LevelSettings
        {
            GameVersion = engine.Version,
            GameDirectory = "$(LevelDirectory)/Game",
            GameExecutableFilePath = "$(GameDirectory)/play.exe",
            GameLevelFilePath = "$(GameDirectory)/data/cave" + engine.Files.LevelExtension,
            ScriptDirectory = "$(LevelDirectory)/Script",
            TenLuaScriptFile = "$(LevelDirectory)/cave.lua",
            FontTextureFilePath = "$(LevelDirectory)/Font.png",
            SkyTextureFilePath = "$(LevelDirectory)/Sky.png",
            Tr5ExtraSpritesFilePath = "$(LevelDirectory)/Sprites.png",
            SelectedSounds = [7, 3],
            DefaultAmbientLight = new Vector3(0.5f, 1, 2),
            DefaultLightQuality = LightQuality.High,
            TexturePadding = 3,
            EnableCustomSampleRate = true,
            CustomSampleRate = 11025,
            GameEnableExtraBlendingModes = true,
            Tr5LaraType = Tr5LaraType.Invisible,
            Tr5WeatherType = Tr5WeatherType.Snow,
            TrxTextureBitDepth = TrxTextureBitDepth.Bit32,
            MovementProfile = MovementProfile.Default with { StepHeight = 300, GrabGap = 2.5f, RopeGap = 3.5f, PoleGap = 1.5f },
            LaraCanCrawl = engine.Lara.ChoiceOf(!engine.Lara.StartsWithCrawling),
            OnlySquareSurfaces = true
        };

        settings.WadSoundPaths.Add(new WadSoundPath("$(LevelDirectory)/Samples"));
        settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(5, true, false, true, true, settings));

        settings.AutoAssignSoundsIfNoSelection = !settings.AutoAssignSoundsIfNoSelection;
        settings.RemoveUnusedObjects = !settings.RemoveUnusedObjects;
        settings.GameEnableQuickStartFeature = !settings.GameEnableQuickStartFeature;
        settings.GameEnableExtraReverbPresets = !settings.GameEnableExtraReverbPresets;
        settings.AgressiveTexturePacking = !settings.AgressiveTexturePacking;
        settings.AgressiveFloordataPacking = !settings.AgressiveFloordataPacking;
        settings.Room32BitLighting = !settings.Room32BitLighting;
        settings.Dither16BitTextures = !settings.Dither16BitTextures;
        settings.CompressTextures = !settings.CompressTextures;
        settings.RemapAnimatedTextures = !settings.RemapAnimatedTextures;
        settings.RearrangeVerticalRooms = !settings.RearrangeVerticalRooms;
        settings.TrxConvertFlybysToCinematicFrames = !settings.TrxConvertFlybysToCinematicFrames;
        settings.TrxUseAlternateGroups = !settings.TrxUseAlternateGroups;

        return settings;
    }

    private static string Describe(LevelSetup setup)
        => JsonSerializer.Serialize(setup, s_withFields);
}
