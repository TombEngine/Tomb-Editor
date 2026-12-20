#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombLib.LevelData;
using TombLib.LevelData.LevelOptions;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Commands.LevelSetup;

/// <summary>
/// The cores of the LevelSetup command group (see <see cref="ILevelSetupServices"/>). The service holds no state: it reads the editor of the accessor when a method runs. Every edit builds a copy of
/// the settings and applies it with <see cref="Editor.UpdateLevelSettingsWithUndo"/>, as the level settings window does, so the change is one undo step.
/// </summary>
/// <param name="editor">Gives the editor.</param>
public sealed class LevelSetupServices(EditorAccessor editor) : ILevelSetupServices
{
    private const int MaxLoadedFiles = 16;

    // The ambient light goes up to 2 per component, as the ambient light of a room does.
    private const float MaxAmbient = 2.0f;

    private Editor Current
        => editor.Current;

    private Level Level
        => Current.Level;

    /// <inheritdoc />
    public LevelSettingsResult Get()
    {
        LevelSettings settings = Level.Settings;

        PathValue PathOf(string? stored)
            => new(stored, string.IsNullOrEmpty(stored) ? null : settings.MakeAbsolute(stored));

        LevelPaths paths = new(
            PathOf(settings.LevelFilePath),
            PathOf(settings.GameDirectory),
            PathOf(settings.GameLevelFilePath),
            PathOf(settings.GameExecutableFilePath),
            PathOf(settings.ScriptDirectory),
            PathOf(settings.TenLuaScriptFile),
            PathOf(settings.FontTextureFilePath),
            PathOf(settings.SkyTextureFilePath),
            PathOf(settings.Tr5ExtraSpritesFilePath));

        LevelOptionValues options = new(
            new ColorValue(settings.DefaultAmbientLight.X, settings.DefaultAmbientLight.Y, settings.DefaultAmbientLight.Z),
            settings.DefaultLightQuality,
            settings.OverrideIndividualLightQualitySettings,
            settings.GameEnableQuickStartFeature,
            settings.GameEnableExtraBlendingModes,
            settings.GameEnableExtraReverbPresets,
            settings.AgressiveTexturePacking,
            settings.AgressiveFloordataPacking,
            settings.Room32BitLighting,
            settings.Dither16BitTextures,
            settings.CompressTextures,
            settings.RemapAnimatedTextures,
            settings.RearrangeVerticalRooms,
            settings.TexturePadding,
            settings.FastMode,
            settings.RemoveUnusedObjects,
            settings.EnableCustomSampleRate ? settings.CustomSampleRate : 0,
            settings.Tr5LaraType,
            settings.Tr5WeatherType,
            settings.TrxTextureBitDepth,
            settings.TrxConvertFlybysToCinematicFrames,
            settings.TrxUseAlternateGroups,
            settings.AutoAssignSoundsIfNoSelection);

        (IReadOnlyList<ResourceFileInfo> wads, int moreWads) = AnswerPage.Take(WadsOf(settings), 0, AnswerPage.MaxLimit);
        (IReadOnlyList<ResourceFileInfo> catalogs, int moreCatalogs) = AnswerPage.Take(CatalogsOf(settings), 0, AnswerPage.MaxLimit);

        LevelSettingsResult result = new(
            settings.GameVersion,
            paths,
            options,
            LevelOptionSupport.UnusedIn(settings.GameVersion),
            wads,
            moreWads,
            catalogs,
            moreCatalogs,
            settings.SelectedSounds.Count,
            settings.Textures.Count,
            settings.ImportedGeometries.Count,
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public EditLevelSettingsResult Edit(EditLevelSettingsArguments arguments)
    {
        LevelSettings settings = Level.Settings;
        LevelSettings replacement = settings.Clone();
        var changed = new List<string>();
        var notes = new List<string>();

        void Set<T>(string name, T? value, T current, Action<T> apply)
            where T : struct
        {
            if (value is not { } given || EqualityComparer<T>.Default.Equals(given, current))
                return;

            apply(given);
            changed.Add(name);
        }

        void SetPath(string name, string? value, string? current, Action<string?> apply, bool emptyIsDefault)
        {
            if (value is null)
                return;

            string? stored = emptyIsDefault && value.Length == 0 ? null : value;

            if (!emptyIsDefault && string.IsNullOrWhiteSpace(value))
                throw new CommandInvalidArgumentsException($"The path {name} cannot be empty.");

            if (stored == current)
                return;

            apply(stored);
            changed.Add(name);
        }

        if (arguments.Engine is { } engine && engine != settings.GameVersion)
        {
            if (!Enum.IsDefined(engine))
                throw new CommandInvalidArgumentsException($"The game version {engine} is not known.");

            // The level settings window changes the extension of the compiled level file with the game version.
            replacement.GameVersion = engine;
            replacement.ConvertLevelExtension();
            changed.Add("engine");
        }

        SetPath("gameDirectory", arguments.GameDirectory, settings.GameDirectory, value => replacement.GameDirectory = value, false);
        SetPath("gameLevelFilePath", arguments.GameLevelFilePath, replacement.GameLevelFilePath, value => replacement.GameLevelFilePath = value, false);
        SetPath("gameExecutableFilePath", arguments.GameExecutableFilePath, settings.GameExecutableFilePath, value => replacement.GameExecutableFilePath = value, false);
        SetPath("scriptDirectory", arguments.ScriptDirectory, settings.ScriptDirectory, value => replacement.ScriptDirectory = value, false);
        SetPath("tenLuaScriptFile", arguments.TenLuaScriptFile, settings.TenLuaScriptFile, value => replacement.TenLuaScriptFile = value, false);
        SetPath("fontTextureFilePath", arguments.FontTextureFilePath, settings.FontTextureFilePath, value => replacement.FontTextureFilePath = value, true);
        SetPath("skyTextureFilePath", arguments.SkyTextureFilePath, settings.SkyTextureFilePath, value => replacement.SkyTextureFilePath = value, true);
        SetPath("tr5ExtraSpritesFilePath", arguments.Tr5ExtraSpritesFilePath, settings.Tr5ExtraSpritesFilePath, value => replacement.Tr5ExtraSpritesFilePath = value, true);

        if (arguments.DefaultAmbientLight is { } ambient)
            Set("defaultAmbientLight", CheckAmbient(ambient), settings.DefaultAmbientLight, value => replacement.DefaultAmbientLight = value);

        if (arguments.DefaultLightQuality is { } quality && quality is not (LightQuality.Low or LightQuality.Medium or LightQuality.High))
            throw new CommandInvalidArgumentsException($"The light quality {quality} is not one of low, medium and high.");

        Set("defaultLightQuality", arguments.DefaultLightQuality, settings.DefaultLightQuality, value => replacement.DefaultLightQuality = value);
        Set("overrideIndividualLightQualitySettings", arguments.OverrideIndividualLightQualitySettings, settings.OverrideIndividualLightQualitySettings, value => replacement.OverrideIndividualLightQualitySettings = value);
        Set("quickStart", arguments.QuickStart, settings.GameEnableQuickStartFeature, value => replacement.GameEnableQuickStartFeature = value);
        Set("extraBlendingModes", arguments.ExtraBlendingModes, settings.GameEnableExtraBlendingModes ?? false, value => replacement.GameEnableExtraBlendingModes = value);
        Set("extraReverbPresets", arguments.ExtraReverbPresets, settings.GameEnableExtraReverbPresets, value => replacement.GameEnableExtraReverbPresets = value);
        Set("aggressiveTexturePacking", arguments.AggressiveTexturePacking, settings.AgressiveTexturePacking, value => replacement.AgressiveTexturePacking = value);
        Set("aggressiveFloordataPacking", arguments.AggressiveFloordataPacking, settings.AgressiveFloordataPacking, value => replacement.AgressiveFloordataPacking = value);
        Set("room32BitLighting", arguments.Room32BitLighting, settings.Room32BitLighting, value => replacement.Room32BitLighting = value);
        Set("dither16BitTextures", arguments.Dither16BitTextures, settings.Dither16BitTextures, value => replacement.Dither16BitTextures = value);
        Set("compressTextures", arguments.CompressTextures, settings.CompressTextures, value => replacement.CompressTextures = value);
        Set("remapAnimatedTextures", arguments.RemapAnimatedTextures, settings.RemapAnimatedTextures, value => replacement.RemapAnimatedTextures = value);
        Set("rearrangeVerticalRooms", arguments.RearrangeVerticalRooms, settings.RearrangeVerticalRooms, value => replacement.RearrangeVerticalRooms = value);

        if (arguments.TexturePadding is { } padding && (padding < 0 || padding > LevelOptionSupport.MaxTexturePadding))
            throw new CommandInvalidArgumentsException($"The texture padding {padding} is out of range; give from 0 to {LevelOptionSupport.MaxTexturePadding} pixels.");

        Set("texturePadding", arguments.TexturePadding, settings.TexturePadding, value => replacement.TexturePadding = value);
        Set("fastMode", arguments.FastMode, settings.FastMode, value => replacement.FastMode = value);
        Set("removeUnusedObjects", arguments.RemoveUnusedObjects, settings.RemoveUnusedObjects, value => replacement.RemoveUnusedObjects = value);

        if (arguments.CustomSampleRate is { } rate)
        {
            if (rate != 0 && !LevelOptionSupport.SampleRates.Contains(rate))
                throw new CommandInvalidArgumentsException($"The sample rate {rate} is not offered; give 0 or one of {string.Join(", ", LevelOptionSupport.SampleRates)}.");

            Set("customSampleRate", rate, settings.EnableCustomSampleRate ? settings.CustomSampleRate : 0, value =>
            {
                replacement.EnableCustomSampleRate = value != 0;

                if (value != 0)
                    replacement.CustomSampleRate = value;
            });
        }

        Set("tr5LaraType", CheckDefined(arguments.Tr5LaraType), settings.Tr5LaraType, value => replacement.Tr5LaraType = value);
        Set("tr5WeatherType", CheckDefined(arguments.Tr5WeatherType), settings.Tr5WeatherType, value => replacement.Tr5WeatherType = value);
        Set("trxTextureBitDepth", CheckDefined(arguments.TrxTextureBitDepth), settings.TrxTextureBitDepth, value => replacement.TrxTextureBitDepth = value);
        Set("trxConvertFlybysToCinematicFrames", arguments.TrxConvertFlybysToCinematicFrames, settings.TrxConvertFlybysToCinematicFrames, value => replacement.TrxConvertFlybysToCinematicFrames = value);
        Set("trxUseAlternateGroups", arguments.TrxUseAlternateGroups, settings.TrxUseAlternateGroups, value => replacement.TrxUseAlternateGroups = value);
        Set("autoAssignSoundsIfNoSelection", arguments.AutoAssignSoundsIfNoSelection, settings.AutoAssignSoundsIfNoSelection, value => replacement.AutoAssignSoundsIfNoSelection = value);

        ChangeSounds(replacement, arguments.SelectSounds, arguments.DeselectSounds, changed, notes);
        NoteUnused(arguments, replacement.GameVersion, notes);

        if (changed.Count > 0)
        {
            EnsureNoResourceChangePending();
            Current.UpdateLevelSettingsWithUndo(replacement);
        }

        return new EditLevelSettingsResult(Get(), changed, notes);
    }

    /// <inheritdoc />
    public LevelResourcesResult AddWads(AddWadsArguments arguments)
    {
        LevelSettings settings = Level.Settings;

        if (arguments.Paths.Count == 0 || arguments.Paths.Count > MaxLoadedFiles)
            throw new CommandInvalidArgumentsException($"Give from 1 to {MaxLoadedFiles} files; there are {arguments.Paths.Count}.");

        string[] paths = [.. arguments.Paths.Select(path => ToFullPath(settings, path))];

        CheckNotLoaded(paths, settings.Wads.Select(wad => settings.MakeAbsolute(wad.Path)), "wad");

        // The wads keep paths relative to the level folder, as the Add wad command stores them. ReferencedWad loads without a dialog when it gets no dialog handler.
        ReferencedWad[] wads = [.. paths.Select(path => new ReferencedWad(settings, settings.MakeRelative(path, VariableType.LevelDirectory)))];
        string[] failures = [.. paths.Zip(wads).Where(static pair => pair.Second.LoadException is not null).Select(static pair => $"{pair.First}: {pair.Second.LoadException.Message}")];

        if (failures.Length > 0)
            throw new CommandRefusedException("No wad was loaded, because these files could not be read: " + string.Join("; ", failures), PopupType.Warning);

        var notes = new List<string>();
        var catalogs = new List<ReferencedSoundCatalog>();

        if (arguments.LoadCatalogs)
        {
            HashSet<string> loadedCatalogs = [.. settings.SoundCatalogs.Select(catalog => settings.MakeAbsolute(catalog.Path) ?? string.Empty)];

            foreach (string path in paths)
            {
                // The catalog that belongs to a wad lies next to it (EditorActions.AddWad): the sfx of a wad, the xml of a wad2.
                string? companion = Path.GetExtension(path).ToLowerInvariant() switch
                {
                    ".wad" => Path.ChangeExtension(path, ".sfx"),
                    ".wad2" => Path.ChangeExtension(path, ".xml"),
                    _ => null
                };

                if (companion is null || !File.Exists(companion) || loadedCatalogs.Contains(companion))
                    continue;

                var catalog = new ReferencedSoundCatalog(settings, settings.MakeRelative(companion, VariableType.LevelDirectory));

                if (catalog.LoadException is { } exception)
                    notes.Add($"The sound catalog '{companion}' could not be read and was left out: {exception.Message}");
                else
                    catalogs.Add(catalog);
            }
        }

        if (wads.Any(static wad => wad.Wad?.HasUnknownData ?? false))
            notes.Add("A wad2 is of a newer version than the editor; some of its data was lost.");

        LevelSettings replacement = settings.Clone();

        // The Add wad command puts the new wads and their catalogs first (EditorActions.AddWadsToLevel).
        replacement.Wads.InsertRange(0, wads);
        replacement.SoundCatalogs.InsertRange(0, catalogs);

        foreach (ReferencedSoundCatalog catalog in catalogs)
            SelectAll(replacement, catalog);

        TRVersion.Game before = settings.GameVersion;

        if (arguments.SwitchEngine)
            SwitchEngine(replacement, notes);

        EnsureNoResourceChangePending();
        Current.UpdateLevelSettingsWithUndo(replacement);

        return Resources(before, notes);
    }

    /// <inheritdoc />
    public LevelResourcesResult RemoveWad(RemoveResourceArguments arguments)
    {
        LevelSettings settings = Level.Settings;

        CheckFingerprint(arguments.Fingerprint);

        if (arguments.Index < 0 || arguments.Index >= settings.Wads.Count)
            throw new CommandInvalidArgumentsException($"The level has no wad {arguments.Index}; it has {settings.Wads.Count}.");

        LevelSettings replacement = settings.Clone();

        replacement.Wads.RemoveAt(arguments.Index);

        EnsureNoResourceChangePending();
        Current.UpdateLevelSettingsWithUndo(replacement);

        return Resources(settings.GameVersion, []);
    }

    /// <inheritdoc />
    public LevelResourcesResult AddSoundCatalog(AddSoundCatalogArguments arguments)
    {
        LevelSettings settings = Level.Settings;
        string path = ToFullPath(settings, arguments.Path);

        CheckNotLoaded([path], settings.SoundCatalogs.Select(catalog => settings.MakeAbsolute(catalog.Path)), "sound catalog");

        var catalog = new ReferencedSoundCatalog(settings, settings.MakeRelative(path, VariableType.LevelDirectory));

        if (catalog.LoadException is { } exception)
            throw new CommandRefusedException($"The sound catalog could not be read from '{path}': {exception.Message}", PopupType.Warning);

        LevelSettings replacement = settings.Clone();

        replacement.SoundCatalogs.Add(catalog);

        if (arguments.SelectAllSounds)
            SelectAll(replacement, catalog);

        EnsureNoResourceChangePending();
        Current.UpdateLevelSettingsWithUndo(replacement);

        return Resources(settings.GameVersion, []);
    }

    /// <inheritdoc />
    public LevelResourcesResult RemoveSoundCatalog(RemoveResourceArguments arguments)
    {
        LevelSettings settings = Level.Settings;

        CheckFingerprint(arguments.Fingerprint);

        if (arguments.Index < 0 || arguments.Index >= settings.SoundCatalogs.Count)
            throw new CommandInvalidArgumentsException($"The level has no sound catalog {arguments.Index}; it has {settings.SoundCatalogs.Count}.");

        LevelSettings replacement = settings.Clone();

        replacement.SoundCatalogs.RemoveAt(arguments.Index);

        EnsureNoResourceChangePending();
        Current.UpdateLevelSettingsWithUndo(replacement);

        return Resources(settings.GameVersion, ["The selected sounds stay selected; a sound that no catalog holds any more is left out by the compiler."]);
    }

    private LevelResourcesResult Resources(TRVersion.Game before, IReadOnlyList<string> notes)
    {
        LevelSettings settings = Level.Settings;
        LevelSettingsResult read = Get();
        int missing = Level.ExistingRooms.SelectMany(static room => room.Objects).Count(instance => instance is ItemInstance && ObjectList.IsMissing(instance, settings));

        return new LevelResourcesResult(settings.GameVersion, settings.GameVersion != before, read.Wads, read.SoundCatalogs, settings.SelectedSounds.Count, missing, notes, read.Fingerprint);
    }

    // The Add wad command switches the game version when every wad has one version that differs from the level's, and takes TRNG for TR4 wads when TRNG is the default of new projects
    // (EditorActions.AutoswitchGameVersion). The command tells about mixed versions in its answer instead of a message.
    private void SwitchEngine(LevelSettings replacement, List<string> notes)
    {
        Wad2[] wads = [.. replacement.Wads.Select(static wad => wad.Wad).OfType<Wad2>()];

        if (wads.Length == 0)
            return;

        TRVersion.Game incoming = wads[0].GameVersion.Native();

        if (wads.Any(wad => wad.GameVersion.Native() != incoming))
        {
            notes.Add("The wads of the level have different game versions; remove the wrong ones or fix them in WadTool.");
            return;
        }

        if (incoming == replacement.GameVersion.Native())
            return;

        if (incoming == TRVersion.Game.TR4 && Current.Configuration.Editor_DefaultProjectGameVersion == TRVersion.Game.TRNG)
            incoming = TRVersion.Game.TRNG;

        replacement.GameVersion = incoming;
        replacement.ConvertLevelExtension();
        notes.Add($"The game version changed to {incoming} to match the wads.");
    }

    private static void SelectAll(LevelSettings settings, ReferencedSoundCatalog catalog)
    {
        if (catalog.Sounds is null)
            return;

        foreach (int id in catalog.Sounds.SoundInfos.Select(static sound => sound.Id).Where(id => !settings.SelectedSounds.Contains(id)))
            settings.SelectedSounds.Add(id);
    }

    private static void ChangeSounds(LevelSettings replacement, IReadOnlyList<int>? select, IReadOnlyList<int>? deselect, List<string> changed, List<string> notes)
    {
        if (select is not null && deselect is not null && select.Intersect(deselect).Any())
            throw new CommandInvalidArgumentsException("A sound is both selected and deselected.");

        HashSet<int> known = [.. replacement.SoundCatalogs.Where(static catalog => catalog.Sounds is not null).SelectMany(static catalog => catalog.Sounds.SoundInfos).Select(static sound => sound.Id)];
        bool soundsChanged = false;

        foreach (int id in select ?? [])
        {
            if (!known.Contains(id))
                notes.Add($"No sound catalog of the level holds the sound {id}; the compiler leaves it out until one does.");

            if (!replacement.SelectedSounds.Contains(id))
            {
                replacement.SelectedSounds.Add(id);
                soundsChanged = true;
            }
        }

        foreach (int id in deselect ?? [])
            soundsChanged |= replacement.SelectedSounds.Remove(id);

        if (soundsChanged)
            changed.Add("selectedSounds");
    }

    private static void NoteUnused(EditLevelSettingsArguments arguments, TRVersion.Game version, List<string> notes)
    {
        (LevelOption Option, bool Given, string Name)[] given =
        [
            (LevelOption.QuickStart, arguments.QuickStart is not null, "quickStart"),
            (LevelOption.ExtraBlendingModes, arguments.ExtraBlendingModes is not null, "extraBlendingModes"),
            (LevelOption.ExtraReverbPresets, arguments.ExtraReverbPresets is not null, "extraReverbPresets"),
            (LevelOption.AggressiveTexturePacking, arguments.AggressiveTexturePacking is not null, "aggressiveTexturePacking"),
            (LevelOption.AggressiveFloordataPacking, arguments.AggressiveFloordataPacking is not null, "aggressiveFloordataPacking"),
            (LevelOption.Room32BitLighting, arguments.Room32BitLighting is not null, "room32BitLighting"),
            (LevelOption.Dither16BitTextures, arguments.Dither16BitTextures is not null, "dither16BitTextures"),
            (LevelOption.CompressTextures, arguments.CompressTextures is not null, "compressTextures"),
            (LevelOption.RemapAnimatedTextures, arguments.RemapAnimatedTextures is not null, "remapAnimatedTextures"),
            (LevelOption.RearrangeVerticalRooms, arguments.RearrangeVerticalRooms is not null, "rearrangeVerticalRooms"),
            (LevelOption.FontAndSky, arguments.FontTextureFilePath is not null || arguments.SkyTextureFilePath is not null, "fontTextureFilePath and skyTextureFilePath"),
            (LevelOption.Tr5LaraType, arguments.Tr5LaraType is not null || arguments.Tr5ExtraSpritesFilePath is not null, "tr5LaraType and tr5ExtraSpritesFilePath"),
            (LevelOption.Tr5WeatherType, arguments.Tr5WeatherType is not null, "tr5WeatherType"),
            (LevelOption.TrxTextureBitDepth, arguments.TrxTextureBitDepth is not null, "trxTextureBitDepth"),
            (LevelOption.TrxConvertFlybysToCinematicFrames, arguments.TrxConvertFlybysToCinematicFrames is not null, "trxConvertFlybysToCinematicFrames"),
            (LevelOption.TrxUseAlternateGroups, arguments.TrxUseAlternateGroups is not null, "trxUseAlternateGroups")
        ];

        foreach ((LevelOption option, bool isGiven, string name) in given)
        {
            if (isGiven && !LevelOptionSupport.IsUsed(option, version))
                notes.Add($"{version} does not use {name}; the value is stored for another game version.");
        }
    }

    private static T? CheckDefined<T>(T? value)
        where T : struct, Enum
        => value is not { } given || Enum.IsDefined(given) ? value : throw new CommandInvalidArgumentsException($"The value {given} is not known.");

    private static Vector3 CheckAmbient(ColorValue color)
    {
        foreach (float component in new[] { color.R, color.G, color.B })
        {
            if (!float.IsFinite(component) || component < 0.0f || component > MaxAmbient)
                throw new CommandInvalidArgumentsException($"The ambient light component {component} is out of range; give from 0 to {MaxAmbient}.");
        }

        return new Vector3(color.R, color.G, color.B);
    }

    private static IReadOnlyList<ResourceFileInfo> WadsOf(LevelSettings settings)
        => [.. settings.Wads.Select((wad, index) => new ResourceFileInfo(
            index,
            new PathValue(wad.Path, string.IsNullOrEmpty(wad.Path) ? null : settings.MakeAbsolute(wad.Path)),
            wad.Wad is not null && wad.LoadException is null,
            wad.LoadException?.Message,
            wad.Wad?.GameVersion,
            wad.Wad is { } loaded ? loaded.Moveables.Count + loaded.Statics.Count : 0))];

    private static IReadOnlyList<ResourceFileInfo> CatalogsOf(LevelSettings settings)
        => [.. settings.SoundCatalogs.Select((catalog, index) => new ResourceFileInfo(
            index,
            new PathValue(catalog.Path, string.IsNullOrEmpty(catalog.Path) ? null : settings.MakeAbsolute(catalog.Path)),
            catalog.Sounds is not null && catalog.LoadException is null,
            catalog.LoadException?.Message,
            null,
            catalog.Sounds?.SoundInfos.Count ?? 0))];

    private static void CheckNotLoaded(string[] paths, IEnumerable<string?> loaded, string what)
    {
        string? repeated = paths.GroupBy(static path => path, StringComparer.OrdinalIgnoreCase).FirstOrDefault(static group => group.Count() > 1)?.Key;

        if (repeated is not null)
            throw new CommandInvalidArgumentsException($"The file '{repeated}' is given twice.");

        string? present = loaded.FirstOrDefault(path => path is not null && paths.Contains(path, StringComparer.OrdinalIgnoreCase));

        if (present is not null)
            throw new CommandRefusedException($"The file '{present}' is already a {what} of the level; nothing was loaded.", PopupType.Info);
    }

    private void CheckFingerprint(string fingerprint)
    {
        if (!string.Equals(fingerprint, Get().Fingerprint, StringComparison.Ordinal))
            throw new CommandRefusedException("The level settings changed; read them again with levelSettings.get.", PopupType.Warning);
    }

    private void EnsureNoResourceChangePending()
    {
        if (!Current.EnsureNoResourceChangePending())
            throw new CommandRefusedException("A level resource is still being reloaded; try again when it finishes.", PopupType.Info);
    }

    private static string ToFullPath(LevelSettings settings, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new CommandInvalidArgumentsException("A path is empty.");

        string fullPath;

        if (Path.IsPathRooted(path))
            fullPath = Path.GetFullPath(path);
        else if (!string.IsNullOrEmpty(settings.LevelFilePath))
            fullPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(settings.LevelFilePath) ?? string.Empty, path));
        else
            throw new CommandInvalidArgumentsException($"The path '{path}' is relative and the level is not saved yet; give a full path.");

        if (!File.Exists(fullPath))
            throw new CommandInvalidArgumentsException($"No file is at '{fullPath}'.");

        return fullPath;
    }
}
