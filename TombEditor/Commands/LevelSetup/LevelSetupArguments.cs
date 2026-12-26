#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelSetup;

/// <summary>The arguments of <c>levelSettings.edit</c>; every value that is left out stays.</summary>
/// <param name="Engine">The game version.</param>
/// <param name="GameDirectory">The folder of the game.</param>
/// <param name="GameLevelFilePath">The compiled level file.</param>
/// <param name="GameExecutableFilePath">The game executable.</param>
/// <param name="ScriptDirectory">The script folder.</param>
/// <param name="TenLuaScriptFile">The Lua script of a Tomb Engine level.</param>
/// <param name="FontTextureFilePath">The font texture.</param>
/// <param name="SkyTextureFilePath">The sky texture.</param>
/// <param name="Tr5ExtraSpritesFilePath">The TR5 extra sprites texture.</param>
/// <param name="DefaultAmbientLight">The ambient light of new rooms.</param>
/// <param name="DefaultLightQuality">The light quality of the level.</param>
/// <param name="OverrideIndividualLightQualitySettings">Whether the quality of the level overrides that of each light.</param>
/// <param name="QuickStart">The quick start of TR4.</param>
/// <param name="ExtraBlendingModes">The extra blending modes of TR4.</param>
/// <param name="ExtraReverbPresets">The extra reverb presets of TR4.</param>
/// <param name="AggressiveTexturePacking">The aggressive packing of the textures.</param>
/// <param name="AggressiveFloordataPacking">The aggressive packing of the floor data.</param>
/// <param name="Room32BitLighting">The 32-bit lighting of TRNG rooms.</param>
/// <param name="Dither16BitTextures">The dithering of 16-bit textures.</param>
/// <param name="CompressTextures">The compression of Tomb Engine textures.</param>
/// <param name="RemapAnimatedTextures">The remapping of the animated textures.</param>
/// <param name="RearrangeVerticalRooms">The rearrangement of rooms above each other.</param>
/// <param name="TexturePadding">The padding of the textures.</param>
/// <param name="FastMode">The fast compile.</param>
/// <param name="RemoveUnusedObjects">The removal of unused objects.</param>
/// <param name="CustomSampleRate">The custom sample rate.</param>
/// <param name="Tr5LaraType">The outfit of Lara in TR5.</param>
/// <param name="Tr5WeatherType">The weather of TR5.</param>
/// <param name="TrxTextureBitDepth">The bit depth of TRX textures.</param>
/// <param name="TrxConvertFlybysToCinematicFrames">The conversion of flybys in TRX.</param>
/// <param name="TrxUseAlternateGroups">The flip groups of TRX.</param>
/// <param name="AutoAssignSoundsIfNoSelection">Whether the compiler picks the sounds when none are selected.</param>
/// <param name="SelectSounds">The sounds to select.</param>
/// <param name="DeselectSounds">The sounds to deselect.</param>
/// <param name="AddSampleFolders">The sample folders to add.</param>
/// <param name="RemoveSampleFolders">The sample folders to remove.</param>
public sealed record EditLevelSettingsArguments(
    [property: Description("The game version, with the names that level.summary answers as its engine: tR1 to tR5 (the classic games), tR1X to tR3X (TRX), trng (TRNG), trngce (TRNG Community Edition, which has every feature that the descriptions call TRNG) or tombEngine. The extension of the compiled level file follows it, as in the level settings window; the wads stay as they are.")] TRVersion.Game? Engine = null,
    [property: Description("The folder of the game; it may use the variables of the level settings window such as $(EditorDirectory).")] string? GameDirectory = null,
    [property: Description("The compiled level file, which may start with $(GameDirectory).")] string? GameLevelFilePath = null,
    [property: Description("The game executable that the editor starts, which may start with $(GameDirectory).")] string? GameExecutableFilePath = null,
    [property: Description("The folder of the script of the game.")] string? ScriptDirectory = null,
    [property: Description("The Lua script of a Tomb Engine level.")] string? TenLuaScriptFile = null,
    [property: Description("The font texture (TR4, TR5 and TRNG; TombEngine has a font of its own); an empty text means the default.")] string? FontTextureFilePath = null,
    [property: Description("The sky texture (from TR4); an empty text means the default.")] string? SkyTextureFilePath = null,
    [property: Description("The extra sprites texture of TR5; an empty text means the default.")] string? Tr5ExtraSpritesFilePath = null,
    [property: Description("The ambient light that new rooms get, each component from 0 to 2.")] ColorValue? DefaultAmbientLight = null,
    [property: Description("The light quality of the level: low, medium or high.")] LightQuality? DefaultLightQuality = null,
    [property: Description("Whether the light quality of the level overrides the quality of each light.")] bool? OverrideIndividualLightQualitySettings = null,
    [property: Description("The quick start of the game (TR4 and TRNG).")] bool? QuickStart = null,
    [property: Description("The extra blending modes (TR4 and TRNG).")] bool? ExtraBlendingModes = null,
    [property: Description("The extra reverb presets (TR4 and TRNG).")] bool? ExtraReverbPresets = null,
    [property: Description("The aggressive packing of the textures (all but Tomb Engine).")] bool? AggressiveTexturePacking = null,
    [property: Description("The aggressive packing of the floor data (all but Tomb Engine).")] bool? AggressiveFloordataPacking = null,
    [property: Description("The 32-bit lighting of the rooms (TRNG).")] bool? Room32BitLighting = null,
    [property: Description("The dithering of 16-bit textures (TR2 to TR5 and TRX).")] bool? Dither16BitTextures = null,
    [property: Description("The compression of the textures (Tomb Engine).")] bool? CompressTextures = null,
    [property: Description("The remapping of the animated textures (all but Tomb Engine).")] bool? RemapAnimatedTextures = null,
    [property: Description("The rearrangement of rooms above each other (all but Tomb Engine).")] bool? RearrangeVerticalRooms = null,
    [property: Description("The padding around each texture, in pixels from 0 to 128.")] int? TexturePadding = null,
    [property: Description("Whether the compiler skips the slow steps.")] bool? FastMode = null,
    [property: Description("Whether the compiler leaves out the objects of the wads that the level does not use.")] bool? RemoveUnusedObjects = null,
    [property: Description("The sample rate of the sounds, in hertz: 11025, 22050, 44100 or 48000; 0 turns the custom rate off.")] int? CustomSampleRate = null,
    [property: Description("The outfit of Lara: normal, catsuit, divesuit or invisible (TR5).")] Tr5LaraType? Tr5LaraType = null,
    [property: Description("The weather: normal, rain or snow (TR5).")] Tr5WeatherType? Tr5WeatherType = null,
    [property: Description("The bit depth of the textures: default, bit8, bit16 or bit32 (TRX).")] TrxTextureBitDepth? TrxTextureBitDepth = null,
    [property: Description("Whether the flyby cameras become cinematic frames, which plays no flyby sequences (TRX).")] bool? TrxConvertFlybysToCinematicFrames = null,
    [property: Description("Whether the level uses the flip groups of TRX, which allow groups 0 to 9 only (TRX).")] bool? TrxUseAlternateGroups = null,
    [property: Description("Whether the compiler picks the sounds that the level uses when none are selected.")] bool? AutoAssignSoundsIfNoSelection = null,
    [property: Description("The ids of sounds of the sound catalogs to select, so the compiler includes them.")] IReadOnlyList<int>? SelectSounds = null,
    [property: Description("The ids of sounds to deselect.")] IReadOnlyList<int>? DeselectSounds = null,
    [property: Description("Folders to add after the sound sample folders of the level, in which the compiler looks for the samples of the sounds, subfolders included. Each must exist: a full path, a path relative to the folder of the level, or one that starts with a variable of the level settings window such as $(GameDirectory).")] IReadOnlyList<string>? AddSampleFolders = null,
    [property: Description("Sound sample folders to remove, as levelSettings.get lists them (the stored or the full path).")] IReadOnlyList<string>? RemoveSampleFolders = null);

/// <summary>The arguments of <c>wads.add</c>.</summary>
/// <param name="Paths">The wad files.</param>
/// <param name="LoadCatalogs">Whether the sound catalogs next to the wads are loaded too.</param>
/// <param name="SwitchEngine">Whether the game version follows the wads.</param>
public sealed record AddWadsArguments(
    [property: Description("The full paths of the wad files (wad, wad2), at most 16, or paths relative to the folder of a saved level. They come first in the list of wads, as the Add wad command puts them.")] IReadOnlyList<string> Paths,
    [property: Description("Whether the sound catalog next to each wad (the sfx of a wad, the xml of a wad2) is loaded too, with all its sounds selected, as the level settings window does. True by default.")] bool LoadCatalogs = true,
    [property: Description("Whether the game version of the level switches to that of the wads when all wads have one other version, as the Add wad command does. True by default.")] bool SwitchEngine = true);

/// <summary>The arguments of <c>soundCatalogs.add</c>.</summary>
/// <param name="Path">The catalog file.</param>
/// <param name="SelectAllSounds">Whether all its sounds are selected.</param>
public sealed record AddSoundCatalogArguments(
    [property: Description("The full path of the sound catalog (xml, sfx, txt), or a path relative to the folder of a saved level. It comes last in the list.")] string Path,
    [property: Description("Whether all the sounds of the catalog are selected, so the compiler includes them. False by default, as the level settings window adds a catalog.")] bool SelectAllSounds = false);

/// <summary>The arguments of <c>wads.remove</c> and <c>soundCatalogs.remove</c>.</summary>
/// <param name="Index">The index of the file.</param>
/// <param name="Fingerprint">The fingerprint of <c>levelSettings.get</c>.</param>
public sealed record RemoveResourceArguments(
    [property: Description("The index of the file in its list, as levelSettings.get gives it.")] int Index,
    [property: Description("The fingerprint of the answer of levelSettings.get that the index comes from; the command refuses when the settings changed since.")] string Fingerprint);

/// <summary>The arguments of <c>sounds.list</c>: the filters and the page.</summary>
/// <param name="Name">Only sounds whose name contains this text, or <see langword="null"/> for every name.</param>
/// <param name="Catalog">Only the sounds that the level takes from this sound catalog, or <see langword="null"/> for every catalog.</param>
/// <param name="SelectedOnly">Whether only the selected sounds are listed.</param>
/// <param name="Offset">How many matching sounds to skip.</param>
/// <param name="Limit">The most sounds to answer.</param>
public sealed record SoundListArguments(
    [property: Description("Only sounds whose name contains this text, ignoring case, for example \"door\" or \"footstep\". Without it every name.")] string? Name = null,
    [property: Description("Only the sounds that the level takes from this sound catalog, by its index as levelSettings.get gives it. A sound whose id two catalogs hold is taken from the first of them, so it is listed only under that one. Without it every catalog, and the selected sounds that no catalog holds.")] int? Catalog = null,
    [property: Description("Whether only the selected sounds are listed: those that the compiler includes in the level. False by default.")] bool SelectedOnly = false,
    [property: Description("How many matching sounds to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its sounds.")] int Offset = 0,
    [property: Description("The most sounds to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>The arguments of <c>resources.reload</c>.</summary>
/// <param name="Kinds">The kinds of files to read again.</param>
public sealed record ReloadResourcesArguments(
    [property: Description("The kinds of files to read again from the disk, one or more: wads (as Reload all wads of the Items menu), soundCatalogs (as Reload all sound catalogs) and textures (as Reload all textures of the Textures menu). Every file of a kind is read again; the lists, their order and the paths stay as they are.")] IReadOnlyList<ReloadedResource> Kinds);
