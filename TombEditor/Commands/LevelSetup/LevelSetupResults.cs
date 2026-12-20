#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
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
