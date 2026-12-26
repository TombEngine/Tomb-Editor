#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombEditor.Commands.Objects;
using TombLib.LevelData;
using TombLib.LevelData.LevelOptions;

namespace TombEditor.Commands.LevelSetup;

/// <summary>A path of the level settings.</summary>
/// <param name="Stored">The path as the level stores it.</param>
/// <param name="Resolved">The full path.</param>
public sealed record PathValue(
    [property: Description("The path as the level stores it, with variables such as $(GameDirectory); null for the default.")] string? Stored,
    [property: Description("The full path with the variables replaced; null for the default.")] string? Resolved);

/// <summary>The paths of the level settings.</summary>
/// <param name="LevelFile">The level file.</param>
/// <param name="GameDirectory">The folder of the game.</param>
/// <param name="GameLevelFile">The compiled level file.</param>
/// <param name="GameExecutable">The game executable.</param>
/// <param name="ScriptDirectory">The script folder.</param>
/// <param name="TenLuaScriptFile">The Lua script.</param>
/// <param name="FontTexture">The font texture.</param>
/// <param name="SkyTexture">The sky texture.</param>
/// <param name="Tr5ExtraSprites">The TR5 extra sprites.</param>
public sealed record LevelPaths(
    [property: Description("The project file of the level; null for a level that was never saved.")] PathValue LevelFile,
    [property: Description("The folder of the game.")] PathValue GameDirectory,
    [property: Description("The compiled level file that the compiler writes.")] PathValue GameLevelFile,
    [property: Description("The game executable.")] PathValue GameExecutable,
    [property: Description("The folder of the script of the game.")] PathValue ScriptDirectory,
    [property: Description("The Lua script of a Tomb Engine level.")] PathValue TenLuaScriptFile,
    [property: Description("The font texture (from TR4).")] PathValue FontTexture,
    [property: Description("The sky texture (from TR4).")] PathValue SkyTexture,
    [property: Description("The extra sprites texture of TR5.")] PathValue Tr5ExtraSprites);

/// <summary>The options of the level settings.</summary>
/// <param name="DefaultAmbientLight">The ambient light of new rooms.</param>
/// <param name="DefaultLightQuality">The light quality.</param>
/// <param name="OverrideIndividualLightQualitySettings">Whether the quality overrides that of each light.</param>
/// <param name="QuickStart">The quick start.</param>
/// <param name="ExtraBlendingModes">The extra blending modes.</param>
/// <param name="ExtraReverbPresets">The extra reverb presets.</param>
/// <param name="AggressiveTexturePacking">The aggressive texture packing.</param>
/// <param name="AggressiveFloordataPacking">The aggressive floor data packing.</param>
/// <param name="Room32BitLighting">The 32-bit room lighting.</param>
/// <param name="Dither16BitTextures">The dithering.</param>
/// <param name="CompressTextures">The texture compression.</param>
/// <param name="RemapAnimatedTextures">The remapping of animated textures.</param>
/// <param name="RearrangeVerticalRooms">The rearrangement of rooms.</param>
/// <param name="TexturePadding">The texture padding.</param>
/// <param name="FastMode">The fast compile.</param>
/// <param name="RemoveUnusedObjects">The removal of unused objects.</param>
/// <param name="CustomSampleRate">The custom sample rate.</param>
/// <param name="Tr5LaraType">The outfit of Lara.</param>
/// <param name="Tr5WeatherType">The weather.</param>
/// <param name="TrxTextureBitDepth">The TRX bit depth.</param>
/// <param name="TrxConvertFlybysToCinematicFrames">The TRX flyby conversion.</param>
/// <param name="TrxUseAlternateGroups">The TRX flip groups.</param>
/// <param name="AutoAssignSoundsIfNoSelection">Whether the compiler picks the sounds.</param>
public sealed record LevelOptionValues(
    [property: Description("The ambient light that new rooms get.")] ColorValue DefaultAmbientLight,
    [property: Description("The light quality of the level.")] LightQuality DefaultLightQuality,
    [property: Description("Whether the light quality of the level overrides the quality of each light.")] bool OverrideIndividualLightQualitySettings,
    [property: Description("The quick start of the game (TR4 and TRNG).")] bool QuickStart,
    [property: Description("The extra blending modes (TR4 and TRNG); null when the level leaves it to the game.")] bool? ExtraBlendingModes,
    [property: Description("The extra reverb presets (TR4 and TRNG).")] bool ExtraReverbPresets,
    [property: Description("The aggressive packing of the textures (all but Tomb Engine).")] bool AggressiveTexturePacking,
    [property: Description("The aggressive packing of the floor data (all but Tomb Engine).")] bool AggressiveFloordataPacking,
    [property: Description("The 32-bit lighting of the rooms (TRNG).")] bool Room32BitLighting,
    [property: Description("The dithering of 16-bit textures (TR2 to TR5 and TRX).")] bool Dither16BitTextures,
    [property: Description("The compression of the textures (Tomb Engine).")] bool CompressTextures,
    [property: Description("The remapping of the animated textures (all but Tomb Engine).")] bool RemapAnimatedTextures,
    [property: Description("The rearrangement of rooms above each other (all but Tomb Engine).")] bool RearrangeVerticalRooms,
    [property: Description("The padding around each texture, in pixels.")] int TexturePadding,
    [property: Description("Whether the compiler skips the slow steps.")] bool FastMode,
    [property: Description("Whether the compiler leaves out the objects of the wads that the level does not use.")] bool RemoveUnusedObjects,
    [property: Description("The custom sample rate of the sounds in hertz, or 0 when the game version decides it.")] int CustomSampleRate,
    [property: Description("The outfit of Lara (TR5).")] Tr5LaraType Tr5LaraType,
    [property: Description("The weather (TR5).")] Tr5WeatherType Tr5WeatherType,
    [property: Description("The bit depth of the textures (TRX).")] TrxTextureBitDepth TrxTextureBitDepth,
    [property: Description("Whether the flyby cameras become cinematic frames (TRX).")] bool TrxConvertFlybysToCinematicFrames,
    [property: Description("Whether the level uses the flip groups of TRX (TRX).")] bool TrxUseAlternateGroups,
    [property: Description("Whether the compiler picks the sounds that the level uses when none are selected.")] bool AutoAssignSoundsIfNoSelection);

/// <summary>A wad or a sound catalog of the level.</summary>
/// <param name="Index">The index in its list.</param>
/// <param name="Path">The path.</param>
/// <param name="Loaded">Whether the file loaded.</param>
/// <param name="Error">Why the file did not load.</param>
/// <param name="GameVersion">The game version of a wad.</param>
/// <param name="Count">The number of objects or sounds.</param>
public sealed record ResourceFileInfo(
    [property: Description("The index of the file in its list, from 0; for wads the first file wins when two hold the same object.")] int Index,
    [property: Description("The path of the file, full or relative to the folder of the level.")] PathValue Path,
    [property: Description("Whether the file loaded.")] bool Loaded,
    [property: Description("Why the file did not load, or null.")] string? Error,
    [property: Description("The game version of a wad, or null for a sound catalog or a wad that did not load.")] TRVersion.Game? GameVersion,
    [property: Description("The number of moveables and static meshes of a wad, or of sounds of a catalog.")] int Count);

/// <summary>What <c>levelSettings.get</c> answers.</summary>
/// <param name="Engine">The game version.</param>
/// <param name="Paths">The paths.</param>
/// <param name="Options">The options.</param>
/// <param name="UnusedOptions">The options that the game version does not use.</param>
/// <param name="Wads">The wads.</param>
/// <param name="MoreWads">The number of wads left out.</param>
/// <param name="SoundCatalogs">The sound catalogs.</param>
/// <param name="MoreSoundCatalogs">The number of catalogs left out.</param>
/// <param name="SampleFolders">The sound sample folders.</param>
/// <param name="SelectedSounds">The number of selected sounds.</param>
/// <param name="Textures">The number of level textures.</param>
/// <param name="ImportedGeometries">The number of imported geometry models.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record LevelSettingsResult(
    [property: Description("The game version of the level.")] TRVersion.Game Engine,
    [property: Description("The paths of the level settings.")] LevelPaths Paths,
    [property: Description("The options of the level settings.")] LevelOptionValues Options,
    [property: Description("The options that the game version does not use, as the level settings window turns them off or hides them.")] IReadOnlyList<LevelOption> UnusedOptions,
    [property: Description("The wads, at most 200, in the order in which the level looks objects up.")] IReadOnlyList<ResourceFileInfo> Wads,
    [property: Description("The number of wads after the 200 listed.")] int MoreWads,
    [property: Description("The sound catalogs, at most 200.")] IReadOnlyList<ResourceFileInfo> SoundCatalogs,
    [property: Description("The number of sound catalogs after the 200 listed.")] int MoreSoundCatalogs,
    [property: Description("The folders in which the compiler looks for the samples of the sounds, subfolders included, in the order it looks; a folder that does not exist is skipped. sounds.list tells how many samples of each sound are found.")] IReadOnlyList<PathValue> SampleFolders,
    [property: Description("The number of sounds selected for the compiler.")] int SelectedSounds,
    [property: Description("The number of level textures; textures.list lists them.")] int Textures,
    [property: Description("The number of imported geometry models; importedGeometry.list lists them.")] int ImportedGeometries,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes. wads.remove and soundCatalogs.remove take it.")] string Fingerprint);

/// <summary>What <c>levelSettings.edit</c> answers.</summary>
/// <param name="Settings">The settings after the change.</param>
/// <param name="Changed">The names of what changed.</param>
/// <param name="Notes">The selected sounds that no catalog holds.</param>
public sealed record EditLevelSettingsResult(
    [property: Description("The level settings after the change, as levelSettings.get answers them.")] LevelSettingsResult Settings,
    [property: Description("The names of the arguments whose values changed; empty when the level already had them, and then no undo step was made.")] IReadOnlyList<string> Changed,
    [property: Description("The sounds selected that no sound catalog of the level holds; the compiler leaves them out until one does.")] IReadOnlyList<string> Notes);

/// <summary>What <c>wads.add</c>, <c>wads.remove</c>, <c>soundCatalogs.add</c> and <c>soundCatalogs.remove</c> answer.</summary>
/// <param name="Engine">The game version.</param>
/// <param name="EngineChanged">Whether the game version changed.</param>
/// <param name="Wads">The wads.</param>
/// <param name="SoundCatalogs">The sound catalogs.</param>
/// <param name="SelectedSounds">The number of selected sounds.</param>
/// <param name="MissingObjects">The number of missing objects.</param>
/// <param name="Notes">What to know about the change.</param>
/// <param name="Fingerprint">The fingerprint of <c>levelSettings.get</c> after the change.</param>
public sealed record LevelResourcesResult(
    [property: Description("The game version of the level after the change.")] TRVersion.Game Engine,
    [property: Description("Whether the game version changed to follow the wads.")] bool EngineChanged,
    [property: Description("The wads after the change, at most 200.")] IReadOnlyList<ResourceFileInfo> Wads,
    [property: Description("The sound catalogs after the change, at most 200.")] IReadOnlyList<ResourceFileInfo> SoundCatalogs,
    [property: Description("The number of sounds selected for the compiler.")] int SelectedSounds,
    [property: Description("The number of moveables and static meshes in the rooms that no wad of the level holds; the compiler leaves them out.")] int MissingObjects,
    [property: Description("What to know about the change, such as wads of a game version other than the level's.")] IReadOnlyList<string> Notes,
    [property: Description("The fingerprint of the answer of levelSettings.get after the change.")] string Fingerprint);

/// <summary>A sound of the level, as <c>sounds.list</c> answers it.</summary>
/// <param name="Id">The id of the sound.</param>
/// <param name="Name">The name of the sound.</param>
/// <param name="Catalog">The index of the catalog that the level takes the sound from.</param>
/// <param name="Selected">Whether the sound is selected.</param>
/// <param name="Samples">The number of sample files of the sound.</param>
/// <param name="SamplesFound">The number of those files that are found.</param>
/// <param name="Volume">The volume, in percent.</param>
/// <param name="Range">The range, in sectors.</param>
/// <param name="Chance">The chance that the sound plays, in percent.</param>
/// <param name="Note">That some calls stay silent, or <see langword="null"/>.</param>
public sealed record SoundEntry(
    [property: Description("The id of the sound: the soundId that objects.edit takes for a sound source, and an id that selectSounds and deselectSounds of levelSettings.edit take.")] int Id,
    [property: Description("The name of the sound in its catalog, which objects.edit also takes as soundName (ignoring case). For a selected sound that no catalog holds, its name in the catalog of the game version of the level.")] string Name,
    [property: Description("The index of the sound catalog that the level takes the sound from, as levelSettings.get numbers the catalogs: the first loaded catalog that holds the id. Null for a selected sound that no catalog holds, which the compiler leaves out until a catalog holds it.")] int? Catalog,
    [property: Description("Whether the sound is selected, so the compiler includes it in the level; select and deselect sounds with levelSettings.edit.")] bool Selected,
    [property: Description("The number of sample files (wav) that the catalog names for the sound; 0 for a sound that no catalog holds.")] int Samples,
    [property: Description("The number of those sample files that are found in the sound folders of the level settings; 0 means that none is found. Null when the game version takes its samples from MAIN.SFX (TR2 and TR3) or the catalog names none.")] int? SamplesFound,
    [property: Description("The volume of the sound as SoundTool shows it, in percent of the full volume. Null for a sound that no catalog holds.")] int? Volume,
    [property: Description("The range as SoundTool shows it: the distance at which the sound fades out, in sectors of 1024 units. Null for a sound that no catalog holds.")] int? Range,
    [property: Description("The chance as SoundTool shows it: how often the sound plays when the game, a trigger or a script calls for it, in percent. Null for a sound that no catalog holds.")] int? Chance,
    [property: Description("How many calls the engine of the level leaves silent because of the chance of the sound; left out when it plays every call.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Note = null);

/// <summary>What <c>sounds.list</c> answers: one page of the sounds that match the filters.</summary>
/// <param name="Sounds">The sounds of the page.</param>
/// <param name="Total">The number of sounds that match the filters.</param>
/// <param name="Offset">The offset of the first sound of the page among the matches.</param>
/// <param name="Remaining">The number of matching sounds after the page.</param>
/// <param name="InCatalogs">The number of sounds of the loaded catalogs.</param>
/// <param name="SelectedSounds">The number of selected sounds.</param>
/// <param name="SelectedNotInCatalogs">The number of selected sounds that no catalog holds.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record SoundListResult(
    [property: Description("The sounds of this page, by id: the sounds of the loaded sound catalogs, each id once, and the selected sounds that no catalog holds.")] IReadOnlyList<SoundEntry> Sounds,
    [property: Description("The number of sounds that match the filters, on all pages.")] int Total,
    [property: Description("The position of the first sound of this page among the matches, from 0.")] int Offset,
    [property: Description("The number of matching sounds after this page; ask again with a larger offset to read them.")] int Remaining,
    [property: Description("The number of sounds (distinct ids) that the loaded sound catalogs of the level hold, whatever the filters.")] int InCatalogs,
    [property: Description("The number of selected sounds, whatever the filters.")] int SelectedSounds,
    [property: Description("The number of selected sounds that no loaded catalog holds, whatever the filters; the compiler leaves them out.")] int SelectedNotInCatalogs,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>A file that did not load when <c>resources.reload</c> read it again.</summary>
/// <param name="Kind">The kind of the file.</param>
/// <param name="Index">The index of the file in its list.</param>
/// <param name="Path">The path of the file.</param>
/// <param name="Error">Why the file did not load.</param>
public sealed record ReloadFailure(
    [property: Description("The kind of the file: wads, soundCatalogs or textures.")] ReloadedResource Kind,
    [property: Description("The index of the file in its list, from 0: as levelSettings.get numbers the wads and the sound catalogs, and as textures.list numbers the textures.")] int Index,
    [property: Description("The path of the file, as the level stores it and resolved.")] PathValue Path,
    [property: Description("Why the file did not load, as the loader of the editor tells it.")] string Error);

/// <summary>What <c>resources.reload</c> answers.</summary>
/// <param name="Wads">The number of wads read again.</param>
/// <param name="SoundCatalogs">The number of sound catalogs read again.</param>
/// <param name="Textures">The number of textures read again.</param>
/// <param name="Failed">The files that did not load.</param>
/// <param name="MoreFailed">The number of files that did not load after the listed ones.</param>
/// <param name="MissingObjects">The number of missing objects after the reload.</param>
/// <param name="MissingSounds">The number of selected sounds that no catalog holds after the reload.</param>
/// <param name="Fingerprint">The fingerprint of <c>levelSettings.get</c> after the reload.</param>
/// <param name="UnchangedWads">The indices of the wads whose file is the one that was loaded before, or <see langword="null"/> (then left out of the answer) when there are none.</param>
public sealed record ReloadResourcesResult(
    [property: Description("The number of wads that were read again; 0 when wads were not asked for.")] int Wads,
    [property: Description("The number of sound catalogs that were read again; 0 when soundCatalogs were not asked for.")] int SoundCatalogs,
    [property: Description("The number of level textures that were read again; 0 when textures were not asked for. A texture whose file cannot be read, or that has no path, shows the unloaded placeholder after the reload and is listed in failed.")] int Textures,
    [property: Description("The files of the kinds asked for that did not load, at most 200, in the order of the kinds and then of their lists. Such a file keeps its place in its list and its path: fix the file and reload again, or replace it (wads.remove and wads.add, soundCatalogs.remove and soundCatalogs.add, textures.remove and textures.load). Empty when every file loaded.")] IReadOnlyList<ReloadFailure> Failed,
    [property: Description("The number of files that did not load after the 200 listed.")] int MoreFailed,
    [property: Description("The number of moveables and static meshes in the rooms that no loaded wad of the level holds after the reload; the compiler leaves them out.")] int MissingObjects,
    [property: Description("The number of selected sounds that no loaded sound catalog holds after the reload; the compiler leaves them out.")] int MissingSounds,
    [property: Description("The fingerprint of the answer of levelSettings.get after the reload, which wads.remove and soundCatalogs.remove take.")] string Fingerprint,
    [property: Description("The indices of the wads whose file has not changed since the editor loaded it before, so the reload brought nothing new: when you changed such a wad in WadTool, it is not saved yet (wad.save there). Left out when there are none.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<int>? UnchangedWads = null);
