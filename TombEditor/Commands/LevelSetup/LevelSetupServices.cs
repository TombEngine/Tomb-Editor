#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.LevelResources;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Sounds;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.LevelSetup;

/// <summary>
/// The cores of the LevelSetup command group (see <see cref="ILevelSetupServices"/>). The service belongs to one level session. Every edit builds a copy of the
/// settings and applies it with <see cref="EditorUndoManager.UpdateLevelSettingsWithUndo"/>, as the level settings window does, so the change is one undo step.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="userSettings">Gives the options of the user.</param>
/// <param name="resources">Adds and removes the wads and the sound catalogs of the level.</param>
/// <param name="textures">Reloads the textures of the level.</param>
public sealed class LevelSetupServices(
    LevelSession session,
    EditorUndoManager history,
    ISettings userSettings,
    WadAndCatalogFiles resources,
    LevelTextureFiles textures)
    : ILevelSetupServices
{
    private const int MaxLoadedFiles = 16;

    // The ambient light goes up to 2 per component, as the ambient light of a room does.
    private const float MaxAmbient = 2.0f;

    // The error of a reloaded file without a path.
    private const string NoPathError = "The file has no path, so nothing was read; a texture without a path shows the unloaded placeholder.";

    private Level Level
        => session.Level;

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
            settings.Engine.Options.Unused,
            wads,
            moreWads,
            catalogs,
            moreCatalogs,
            [.. settings.WadSoundPaths.Select(folder => PathOf(folder.Path))],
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

        EnsureUsed(arguments, replacement.GameVersion);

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

        if (arguments.TexturePadding is { } padding && (padding < 0 || padding > OptionRules.MaxTexturePadding))
            throw new CommandInvalidArgumentsException($"The texture padding {padding} is out of range; give from 0 to {OptionRules.MaxTexturePadding} pixels.");

        Set("texturePadding", arguments.TexturePadding, settings.TexturePadding, value => replacement.TexturePadding = value);
        Set("fastMode", arguments.FastMode, settings.FastMode, value => replacement.FastMode = value);
        Set("removeUnusedObjects", arguments.RemoveUnusedObjects, settings.RemoveUnusedObjects, value => replacement.RemoveUnusedObjects = value);

        if (arguments.CustomSampleRate is { } rate)
        {
            if (rate != 0 && !OptionRules.SampleRates.Contains(rate))
                throw new CommandInvalidArgumentsException($"The sample rate {rate} is not offered; give 0 or one of {string.Join(", ", OptionRules.SampleRates)}.");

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

        if (ChangeSampleFolders(replacement, arguments.AddSampleFolders ?? [], arguments.RemoveSampleFolders ?? [], notes))
            changed.Add("sampleFolders");

        if (changed.Count > 0)
        {
            CommandResources.EnsureNoChangePending(history);
            history.UpdateLevelSettingsWithUndo(replacement);
        }

        return new EditLevelSettingsResult(Get(), changed, notes);
    }

    /// <inheritdoc />
    public LevelResourcesResult AddWads(AddWadsArguments arguments)
    {
        LevelSettings settings = Level.Settings;

        if (arguments.Paths.Count == 0 || arguments.Paths.Count > MaxLoadedFiles)
            throw new CommandInvalidArgumentsException($"Give from 1 to {MaxLoadedFiles} files; there are {arguments.Paths.Count}.");

        string[] paths = [.. arguments.Paths.Select(path => CommandResources.FullPathOf(settings, path))];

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
                // The catalog that belongs to a wad lies next to it (LevelWadFiles.Add): the sfx of a wad, the xml of a wad2.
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

        if (wads.Any(static wad => wad.Wad?.HasDamagedData ?? false))
            notes.Add("Parts of a wad2 are damaged and could not be read.");

        LevelSettings replacement = settings.Clone();

        // The Add wad command puts the new wads and their catalogs first (LevelWadFiles.AddLoaded).
        replacement.Wads.InsertRange(0, wads);
        replacement.SoundCatalogs.InsertRange(0, catalogs);

        foreach (ReferencedSoundCatalog catalog in catalogs)
            UsedSounds.AddOfCatalog(replacement, catalog);

        TRVersion.Game before = settings.GameVersion;

        if (arguments.SwitchEngine)
            SwitchEngine(replacement, notes);

        CommandResources.EnsureNoChangePending(history);
        history.UpdateLevelSettingsWithUndo(replacement);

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

        CommandResources.EnsureNoChangePending(history);
        history.UpdateLevelSettingsWithUndo(replacement);

        return Resources(settings.GameVersion, []);
    }

    /// <inheritdoc />
    public LevelResourcesResult AddSoundCatalog(AddSoundCatalogArguments arguments)
    {
        LevelSettings settings = Level.Settings;
        string path = CommandResources.FullPathOf(settings, arguments.Path);

        CheckNotLoaded([path], settings.SoundCatalogs.Select(catalog => settings.MakeAbsolute(catalog.Path)), "sound catalog");

        var catalog = new ReferencedSoundCatalog(settings, settings.MakeRelative(path, VariableType.LevelDirectory));

        if (catalog.LoadException is { } exception)
            throw new CommandRefusedException($"The sound catalog could not be read from '{path}': {exception.Message}", PopupType.Warning);

        LevelSettings replacement = settings.Clone();

        replacement.SoundCatalogs.Add(catalog);

        if (arguments.SelectAllSounds)
            UsedSounds.AddOfCatalog(replacement, catalog);

        CommandResources.EnsureNoChangePending(history);
        history.UpdateLevelSettingsWithUndo(replacement);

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

        CommandResources.EnsureNoChangePending(history);
        history.UpdateLevelSettingsWithUndo(replacement);

        return Resources(settings.GameVersion, ["The selected sounds stay selected; a sound that no catalog holds any more is left out by the compiler."]);
    }

    /// <inheritdoc />
    public SoundListResult ListSounds(SoundListArguments arguments)
    {
        LevelSettings settings = Level.Settings;

        if (arguments.Catalog is { } catalog && (catalog < 0 || catalog >= settings.SoundCatalogs.Count))
            throw new CommandInvalidArgumentsException($"The level has no sound catalog {catalog}; it has {settings.SoundCatalogs.Count}.");

        IReadOnlyList<LevelSound> sounds = LevelSounds.Of(settings);
        LevelSound[] matches = [.. sounds.Where(sound => Matches(sound, arguments))];

        (IReadOnlyList<LevelSound> taken, int remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit);

        // The sound folders are searched once for the page, as the sound list of the level settings window searches them once for its rows.
        List<string> soundPaths = taken.Any(static sound => sound.Info is not null) ? settings.GetRecursiveListOfSoundPaths() : [];

        SoundEntry[] page = [.. taken.Select(sound => new SoundEntry(
            sound.Id,
            sound.Name,
            sound.Catalog,
            sound.Selected,
            sound.Info?.Samples?.Count ?? 0,
            sound.Info?.SampleCount(settings, soundPaths) is { } found and >= 0 ? found : null,
            sound.Info?.Volume,
            sound.Info?.RangeInSectors,
            sound.Info?.Chance,
            NoteOf(sound.Info, settings.GameVersion)))];

        int inCatalogs = sounds.Count(static sound => sound.Info is not null);
        int notInCatalogs = sounds.Count - inCatalogs;
        var result = new SoundListResult(page, matches.Length, arguments.Offset, remaining, inCatalogs, settings.SelectedSounds.Count, notInCatalogs, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    // Every engine draws a random number at each call of a sound with a chance. The compilers write 100 percent as no chance at all, which 0 is as well.
    private static string? NoteOf(WadSoundInfo? sound, TRVersion.Game version) => sound?.Chance switch
    {
        null or >= 100 => null,
        0 => $"{version} plays the sound at every call: a chance of 0 counts as 100.",
        { } chance => $"{version} plays the sound in about {chance} of 100 calls; the others stay silent, also those of a trigger or a script."
    };

    /// <inheritdoc />
    public ReloadResourcesResult ReloadResources(ReloadResourcesArguments arguments)
    {
        if (arguments.Kinds.Count == 0)
            throw new CommandInvalidArgumentsException("Name at least one kind of file to read again: wads, soundCatalogs or textures.");

        foreach (ReloadedResource kind in arguments.Kinds)
        {
            if (!Enum.IsDefined(kind))
                throw new CommandInvalidArgumentsException($"The kind {kind} is not known; give wads, soundCatalogs or textures.");
        }

        CommandResources.EnsureNoChangePending(history);

        HashSet<ReloadedResource> kinds = [.. arguments.Kinds];

        // The reload commands of the menus, without their dialogs: a file that cannot be read keeps its load error, which the answer lists.
        DiskFileStamp?[] loadedWads = [.. Level.Settings.Wads.Select(static wad => wad.Wad?.KnownFile)];

        if (kinds.Contains(ReloadedResource.Wads))
            resources.ReloadWads(null);

        if (kinds.Contains(ReloadedResource.SoundCatalogs))
            resources.ReloadSoundCatalogs(null);

        if (kinds.Contains(ReloadedResource.Textures))
            textures.ReloadAll();

        LevelSettings settings = Level.Settings;
        var failed = new List<ReloadFailure>();

        if (kinds.Contains(ReloadedResource.Wads))
            failed.AddRange(Failures(ReloadedResource.Wads, settings, settings.Wads));

        if (kinds.Contains(ReloadedResource.SoundCatalogs))
            failed.AddRange(Failures(ReloadedResource.SoundCatalogs, settings, settings.SoundCatalogs));

        if (kinds.Contains(ReloadedResource.Textures))
            failed.AddRange(Failures(ReloadedResource.Textures, settings, settings.Textures));

        (IReadOnlyList<ReloadFailure> listed, int moreFailed) = AnswerPage.Take(failed, 0, AnswerPage.MaxLimit);

        return new ReloadResourcesResult(
            kinds.Contains(ReloadedResource.Wads) ? settings.Wads.Count : 0,
            kinds.Contains(ReloadedResource.SoundCatalogs) ? settings.SoundCatalogs.Count : 0,
            kinds.Contains(ReloadedResource.Textures) ? settings.Textures.Count : 0,
            listed,
            moreFailed,
            CountMissingObjects(),
            settings.SelectedAndMissingSounds.Count,
            Get().Fingerprint,
            kinds.Contains(ReloadedResource.Wads) ? UnchangedWads(loadedWads, settings.Wads) : null);
    }

    private static int[]? UnchangedWads(IReadOnlyList<DiskFileStamp?> before, IReadOnlyList<ReferencedWad> wads)
    {
        int[] unchanged = [.. Enumerable.Range(0, Math.Min(before.Count, wads.Count)).Where(index => before[index] is { } file && file == wads[index].Wad?.KnownFile)];

        return unchanged.Length > 0 ? unchanged : null;
    }

    private LevelResourcesResult Resources(TRVersion.Game before, IReadOnlyList<string> notes)
    {
        LevelSettings settings = Level.Settings;
        LevelSettingsResult read = Get();

        return new LevelResourcesResult(settings.GameVersion, settings.GameVersion != before, read.Wads, read.SoundCatalogs, settings.SelectedSounds.Count, CountMissingObjects(), notes, read.Fingerprint);
    }

    // The moveables and static meshes of the rooms that no wad of the level holds.
    private int CountMissingObjects()
    {
        LevelSettings settings = Level.Settings;

        return Level.ExistingRooms.SelectMany(static room => room.Objects).Count(instance => instance is ItemInstance && MissingObjects.IsMissing(instance, settings));
    }

    private static bool Matches(LevelSound sound, SoundListArguments arguments)
    {
        if (arguments.SelectedOnly && !sound.Selected)
            return false;

        if (arguments.Catalog is { } catalog && sound.Catalog != catalog)
            return false;

        return LevelSounds.HasName(sound, arguments.Name);
    }

    // The files of one kind that did not load, by their index in their list. A file without a path is one: a wad or a catalog without a path has a load error, but a texture
    // without a path has none and shows the unloaded placeholder after the reload.
    private static IEnumerable<ReloadFailure> Failures(ReloadedResource kind, LevelSettings settings, IEnumerable<IReloadableResource> files)
    {
        int index = 0;

        foreach (IReloadableResource file in files)
        {
            string? path = file.GetPath();

            if (file.LoadException is { } error)
                yield return new ReloadFailure(kind, index, new PathValue(path, string.IsNullOrEmpty(path) ? null : settings.MakeAbsolute(path)), error.Message);
            else if (string.IsNullOrEmpty(path))
                yield return new ReloadFailure(kind, index, new PathValue(path, null), NoPathError);

            index++;
        }
    }

    // The Add wad command switches the game version when every wad has one version that differs from the level's, and takes TRNG for TR4 wads when TRNG is the default of new projects
    // (LevelWadFiles.MatchGameVersion). The command tells about mixed versions in its answer instead of a message.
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

        // The number of a damaged wad, or of one from a newer version, names no engine. A level saved with it could not be opened again.
        if (incoming == replacement.GameVersion.Native() || !Enum.IsDefined(incoming))
            return;

        // A TR4 wad cannot be told apart from a wad of an NG engine, so the default NG engine of the editor wins over TR4.
        if (incoming == TRVersion.Game.TR4 && userSettings.Get(GeneralSettings.DefaultGameVersion).IsNG())
            incoming = userSettings.Get(GeneralSettings.DefaultGameVersion);

        replacement.GameVersion = incoming;
        replacement.ConvertLevelExtension();
        notes.Add($"The game version changed to {incoming} to match the wads.");
    }

    private static bool ChangeSampleFolders(LevelSettings replacement, IReadOnlyList<string> add, IReadOnlyList<string> remove, List<string> notes)
    {
        foreach (string folder in remove)
        {
            // The stored text names one entry; the default list has other entries that can lead to the same folder, and those stay.
            if (replacement.WadSoundPaths.RemoveAll(path => path.Path == folder) > 0)
                continue;

            string? full = FullFolderOf(folder);

            // A full path also names the entries that depend on the current folder, because levelSettings.get lists them with the path they have now.
            bool isListedPath = Path.IsPathFullyQualified(folder);

            if (full is null || replacement.WadSoundPaths.RemoveAll(path => isListedPath ? ResolvesTo(path, full) : LeadsTo(path, full)) == 0)
                throw new CommandInvalidArgumentsException($"'{folder}' is no sound sample folder of the level; levelSettings.get lists them.");
        }

        bool changed = remove.Count > 0;

        foreach (string folder in add)
        {
            if (string.IsNullOrWhiteSpace(folder))
                throw new CommandInvalidArgumentsException("A sound sample folder is empty.");

            bool isVariable = folder.StartsWith("$(", StringComparison.Ordinal);
            string? full = isVariable ? replacement.MakeAbsolute(folder) : FullFolderOf(folder);

            if (full is null)
                throw new CommandInvalidArgumentsException($"The folder '{folder}' cannot be resolved; give a full path, or save the level first and give a path relative to its folder.");

            if (!Directory.Exists(full))
                throw new CommandInvalidArgumentsException($"No folder is at '{full}'.");

            if (replacement.WadSoundPaths.Any(path => LeadsTo(path, full)))
            {
                notes.Add($"'{folder}' is a sound sample folder of the level already.");
                continue;
            }

            replacement.WadSoundPaths.Add(new WadSoundPath(isVariable ? folder : replacement.MakeRelative(full, VariableType.LevelDirectory)));
            changed = true;
        }

        return changed;

        // The full path of a folder that is given as a full path or relative to a saved level; a path that depends on the current drive or folder of the editor has none.
        string? FullFolderOf(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
                return null;

            if (Path.IsPathFullyQualified(folder))
                return Path.GetFullPath(folder);

            return Path.IsPathRooted(folder) || Path.GetDirectoryName(replacement.LevelFilePath) is not { Length: > 0 } levelFolder
                ? null
                : Path.GetFullPath(Path.Combine(levelFolder, folder));
        }

        // A stored path that is neither full nor starts with a variable depends on the current folder of the program that compiles, so it leads to no certain folder.
        bool LeadsTo(WadSoundPath stored, string folder)
            => (Path.IsPathFullyQualified(stored.Path) || stored.Path.StartsWith("$(", StringComparison.Ordinal)) && ResolvesTo(stored, folder);

        bool ResolvesTo(WadSoundPath stored, string folder)
            => replacement.MakeAbsolute(stored.Path) is { Length: > 0 } resolved
                && string.Equals(Path.TrimEndingDirectorySeparator(resolved), Path.TrimEndingDirectorySeparator(folder), StringComparison.OrdinalIgnoreCase);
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

    // The level settings window disables an option that the game version does not use, so an agent cannot set one either; the same call may switch to a version that uses it.
    private static void EnsureUsed(EditLevelSettingsArguments arguments, TRVersion.Game version)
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
            (LevelOption.FontAndSky, arguments.SkyTextureFilePath is not null, "skyTextureFilePath"),
            (LevelOption.Tr5LaraType, arguments.Tr5LaraType is not null || arguments.Tr5ExtraSpritesFilePath is not null, "tr5LaraType and tr5ExtraSpritesFilePath"),
            (LevelOption.Tr5WeatherType, arguments.Tr5WeatherType is not null, "tr5WeatherType"),
            (LevelOption.TrxTextureBitDepth, arguments.TrxTextureBitDepth is not null, "trxTextureBitDepth"),
            (LevelOption.TrxConvertFlybysToCinematicFrames, arguments.TrxConvertFlybysToCinematicFrames is not null, "trxConvertFlybysToCinematicFrames"),
            (LevelOption.TrxUseAlternateGroups, arguments.TrxUseAlternateGroups is not null, "trxUseAlternateGroups")
        ];

        EngineSpec engine = EngineSpec.OfOrUnknown(version);
        List<string> unused = [.. given.Where(entry => entry.Given && !engine.Options.IsUsed(entry.Option)).Select(static entry => entry.Name)];

        // The font shares its option with the sky, and an engine can use the sky alone.
        if (arguments.FontTextureFilePath is not null && !engine.Textures.HasFontTexture)
            unused.Add("fontTextureFilePath");

        if (unused.Count > 0)
        {
            throw new CommandRefusedException(
                $"{version} does not use {string.Join(", ", unused)}; nothing was changed. Leave them out, or switch the game version in the same call with engine.", PopupType.Info);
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
}
