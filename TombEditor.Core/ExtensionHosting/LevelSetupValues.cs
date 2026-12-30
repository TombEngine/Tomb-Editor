#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads and writes the settings of a level that an extension sees.
/// </summary>
public static class LevelSetupValues
{
    /// <summary>Reads the settings.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The copy.</returns>
    public static LevelSetup Read(LevelSettings settings)
    {
        EngineSpec engine = settings.Engine;

        return new LevelSetup
        {
            Engine = EngineCatalog.GetName(settings.GameVersion),
            GameDirectory = ReadPath(settings.GameDirectory),
            GameExecutable = ReadPath(settings.GameExecutableFilePath),
            GameLevelFile = ReadPath(settings.GameLevelFilePath),
            ScriptDirectory = engine.Files.HasScriptDirectory ? ReadPath(settings.ScriptDirectory) : null,
            LuaScript = engine.Files.HasLuaScript ? ReadPath(settings.TenLuaScriptFile) : null,
            Font = engine.Textures.HasFontTexture ? ReadPath(settings.FontTextureFilePath) : null,
            Sky = engine.Textures.HasSkyTexture ? ReadPath(settings.SkyTextureFilePath) : null,
            ExtraSprites = engine.Textures.HasExtraSprites ? ReadPath(settings.Tr5ExtraSpritesFilePath) : null,
            SampleFolders = engine.Sounds.HasMainSfx ? null : [.. settings.WadSoundPaths.Select(folder => ReadPath(folder.Path))],
            IncludedSounds = [.. settings.SelectedSounds],
            FindsSounds = settings.AutoAssignSoundsIfNoSelection,
            MergedStatics = [.. settings.AutoStaticMeshMerges.Where(static entry => entry.Merge).Select(Read)],
            AmbientLight = settings.DefaultAmbientLight,
            LightQuality = settings.DefaultLightQuality == LightQuality.Default ? LevelLightQuality.Low : Convert<LevelLightQuality>(settings.DefaultLightQuality),
            TexturePadding = settings.TexturePadding,
            RemovesUnusedObjects = settings.RemoveUnusedObjects,
            SampleRate = settings.EnableCustomSampleRate ? settings.CustomSampleRate : 0,
            QuickStart = Used(LevelOption.QuickStart, settings.GameEnableQuickStartFeature),
            ExtraBlendModes = Used(LevelOption.ExtraBlendingModes, settings.GameEnableExtraBlendingModes ?? false),
            ExtraReverbs = Used(LevelOption.ExtraReverbPresets, settings.GameEnableExtraReverbPresets),
            PacksTexturesTightly = Used(LevelOption.AggressiveTexturePacking, settings.AgressiveTexturePacking),
            PacksFloorDataTightly = Used(LevelOption.AggressiveFloordataPacking, settings.AgressiveFloordataPacking),
            Has32BitLight = Used(LevelOption.Room32BitLighting, settings.Room32BitLighting),
            DithersTextures = Used(LevelOption.Dither16BitTextures, settings.Dither16BitTextures),
            CompressesTextures = Used(LevelOption.CompressTextures, settings.CompressTextures),
            RemapsAnimatedTextures = Used(LevelOption.RemapAnimatedTextures, settings.RemapAnimatedTextures),
            SortsRooms = Used(LevelOption.RearrangeVerticalRooms, settings.RearrangeVerticalRooms),
            LaraType = Used(LevelOption.Tr5LaraType, Convert<LevelLaraType>(settings.Tr5LaraType)),
            Weather = Used(LevelOption.Tr5WeatherType, Convert<LevelWeather>(settings.Tr5WeatherType)),
            TextureDepth = Used(LevelOption.TrxTextureBitDepth, Convert<LevelTextureDepth>(settings.TrxTextureBitDepth)),
            ConvertsFlybys = Used(LevelOption.TrxConvertFlybysToCinematicFrames, settings.TrxConvertFlybysToCinematicFrames),
            HasFlipGroups = Used(LevelOption.TrxUseAlternateGroups, settings.TrxUseAlternateGroups),
            Movement = Read(settings.MovementProfile, engine.Lara.CanCrawl ? settings.LaraCanCrawl : null),
            OnlySquareSurfaces = settings.OnlySquareSurfaces
        };

        T? Used<T>(LevelOption option, T value) where T : struct
            => engine.Options.IsUsed(option) ? value : null;

        LevelPath ReadPath(string? path)
            => new(path ?? string.Empty) { FullPath = settings.MakeAbsolute(path) };
    }

    /// <summary>Tells whether two settings are the same, with the same lists.</summary>
    /// <param name="first">The first ones.</param>
    /// <param name="second">The second ones.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    public static bool AreSame(LevelSetup first, LevelSetup second)
        => WithoutLists(first) == WithoutLists(second) && AreSame(first.SampleFolders, second.SampleFolders) && AreSame(first.IncludedSounds, second.IncludedSounds) && AreSame(first.MergedStatics, second.MergedStatics);

    /// <summary>Writes the settings that a change gives, which were checked. The engine is written before, by <see cref="WriteEngine"/>.</summary>
    /// <param name="setup">The change.</param>
    /// <param name="settings">The settings to write to.</param>
    public static void Write(LevelSetup setup, LevelSettings settings)
    {
        Write(setup.GameDirectory, path => settings.GameDirectory = path);
        Write(setup.GameExecutable, path => settings.GameExecutableFilePath = path);
        Write(setup.GameLevelFile, path => settings.GameLevelFilePath = path);
        Write(setup.ScriptDirectory, path => settings.ScriptDirectory = path);
        Write(setup.LuaScript, path => settings.TenLuaScriptFile = path);
        Write(setup.Font, path => settings.FontTextureFilePath = EmptyToNull(path));
        Write(setup.Sky, path => settings.SkyTextureFilePath = EmptyToNull(path));
        Write(setup.ExtraSprites, path => settings.Tr5ExtraSpritesFilePath = EmptyToNull(path));

        if (setup.SampleFolders is { } folders)
            settings.WadSoundPaths = [.. folders.Select(static folder => new WadSoundPath(folder.Text))];

        if (setup.IncludedSounds is { } sounds)
            settings.SelectedSounds = [.. sounds];

        // In the order of the level settings window.
        if (setup.MergedStatics is { } statics)
            settings.AutoStaticMeshMerges = [.. statics.OrderBy(static entry => entry.Slot).Select(entry => new AutoStaticMeshMergeEntry(entry.Slot, true, entry.ShadesAreEffects, entry.TintsAmbientLight, entry.ClearsShades, settings))];

        settings.AutoAssignSoundsIfNoSelection = setup.FindsSounds ?? settings.AutoAssignSoundsIfNoSelection;
        settings.DefaultAmbientLight = setup.AmbientLight ?? settings.DefaultAmbientLight;
        settings.TexturePadding = setup.TexturePadding ?? settings.TexturePadding;
        settings.RemoveUnusedObjects = setup.RemovesUnusedObjects ?? settings.RemoveUnusedObjects;
        settings.OnlySquareSurfaces = setup.OnlySquareSurfaces ?? settings.OnlySquareSurfaces;

        if (setup.LightQuality is { } quality)
            settings.DefaultLightQuality = Convert<LightQuality>(quality);

        if (setup.SampleRate is { } rate)
        {
            settings.EnableCustomSampleRate = rate != 0;
            settings.CustomSampleRate = rate != 0 ? rate : settings.CustomSampleRate;
        }

        if (setup.Movement is { } movement)
        {
            settings.MovementProfile = GetProfile(movement);

            if (settings.Engine.Lara.CanCrawl)
                settings.LaraCanCrawl = movement.CanCrawl is { } crawls ? settings.Engine.Lara.ChoiceOf(crawls) : null;
        }

        WriteOptions(setup, settings);
    }

    /// <summary>Gives a level another engine, as the level settings window does.</summary>
    /// <param name="engine">The engine.</param>
    /// <param name="settings">The settings to write to.</param>
    public static void WriteEngine(EngineSpec engine, LevelSettings settings)
    {
        if (settings.Engine == engine)
            return;

        settings.GameVersion = engine.Version;
        settings.ConvertLevelExtension();
    }

    /// <summary>Gets the movement of Lara as a level keeps it.</summary>
    /// <param name="movement">The movement.</param>
    /// <returns>The values.</returns>
    public static MovementProfile GetProfile(LevelMovement movement) => new(
        movement.StepHeight,
        movement.ClimbHeight,
        movement.CrawlHeight,
        movement.Headroom,
        movement.SwimHeight,
        movement.SafeDropHeight,
        movement.WaterExitHeight,
        movement.LandingGap,
        movement.GrabGap,
        movement.JumpLandingRise,
        movement.JumpGrabRise,
        movement.RopeGap,
        movement.PoleGap);

    private static void WriteOptions(LevelSetup setup, LevelSettings settings)
    {
        settings.GameEnableQuickStartFeature = setup.QuickStart ?? settings.GameEnableQuickStartFeature;
        settings.GameEnableExtraReverbPresets = setup.ExtraReverbs ?? settings.GameEnableExtraReverbPresets;
        settings.AgressiveTexturePacking = setup.PacksTexturesTightly ?? settings.AgressiveTexturePacking;
        settings.AgressiveFloordataPacking = setup.PacksFloorDataTightly ?? settings.AgressiveFloordataPacking;
        settings.Room32BitLighting = setup.Has32BitLight ?? settings.Room32BitLighting;
        settings.Dither16BitTextures = setup.DithersTextures ?? settings.Dither16BitTextures;
        settings.CompressTextures = setup.CompressesTextures ?? settings.CompressTextures;
        settings.RemapAnimatedTextures = setup.RemapsAnimatedTextures ?? settings.RemapAnimatedTextures;
        settings.RearrangeVerticalRooms = setup.SortsRooms ?? settings.RearrangeVerticalRooms;
        settings.TrxConvertFlybysToCinematicFrames = setup.ConvertsFlybys ?? settings.TrxConvertFlybysToCinematicFrames;
        settings.TrxUseAlternateGroups = setup.HasFlipGroups ?? settings.TrxUseAlternateGroups;

        // A level that never had a choice keeps none, as in the window.
        if (setup.ExtraBlendModes is { } blendModes && blendModes != (settings.GameEnableExtraBlendingModes ?? false))
            settings.GameEnableExtraBlendingModes = blendModes;

        if (setup.LaraType is { } laraType)
            settings.Tr5LaraType = Convert<Tr5LaraType>(laraType);

        if (setup.Weather is { } weather)
            settings.Tr5WeatherType = Convert<Tr5WeatherType>(weather);

        if (setup.TextureDepth is { } depth)
            settings.TrxTextureBitDepth = Convert<TrxTextureBitDepth>(depth);
    }

    // Two records with lists are equal only with the same list.
    private static LevelSetup WithoutLists(LevelSetup setup)
        => setup with { SampleFolders = null, IncludedSounds = null, MergedStatics = null };

    private static bool AreSame<T>(IReadOnlyList<T>? first, IReadOnlyList<T>? second)
        => first is null || second is null ? first == second : first.SequenceEqual(second);

    private static void Write(LevelPath? path, Action<string> write)
    {
        if (path is not null)
            write(path.Text);
    }

    private static string? EmptyToNull(string text)
        => text.Length == 0 ? null : text;

    private static MergedStatic Read(AutoStaticMeshMergeEntry entry)
        => new(entry.meshId) { ShadesAreEffects = entry.InterpretShadesAsEffect, TintsAmbientLight = entry.TintAsAmbient, ClearsShades = entry.ClearShades };

    private static LevelMovement Read(MovementProfile profile, bool? canCrawl) => new()
    {
        StepHeight = profile.StepHeight,
        ClimbHeight = profile.ClimbHeight,
        CrawlHeight = profile.CrawlHeight,
        Headroom = profile.Headroom,
        SwimHeight = profile.SwimHeight,
        SafeDropHeight = profile.SafeDropHeight,
        WaterExitHeight = profile.WaterExitHeight,
        LandingGap = profile.LandingGap,
        GrabGap = profile.GrabGap,
        JumpLandingRise = profile.JumpLandingRise,
        JumpGrabRise = profile.JumpGrabRise,
        RopeGap = profile.RopeGap,
        PoleGap = profile.PoleGap,
        CanCrawl = canCrawl
    };

    // Both sides have the same names, and other numbers.
    private static T Convert<T>(Enum value) where T : struct, Enum
        => Enum.Parse<T>(value.ToString());
}
