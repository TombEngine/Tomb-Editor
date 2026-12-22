#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelInfo;

/// <summary>The number of objects of one kind in the level.</summary>
/// <param name="Kind">The kind, as <c>objects.list</c> names it.</param>
/// <param name="Count">The number of objects of the kind.</param>
public sealed record ObjectKindCount(
    [property: Description("The kind of object, as objects.list names it: moveable, static, light, camera, flybyCamera, sink, soundSource, sprite, memo, importedGeometry, boxVolume, sphereVolume, portal, trigger or ghostBlock.")] string Kind,
    [property: Description("The number of objects of the kind in all the rooms, flip rooms included.")] int Count);

/// <summary>A file that the level refers to: a wad or a sound catalog.</summary>
/// <param name="Index">The index of the file in its list.</param>
/// <param name="Path">The path as the level stores it.</param>
/// <param name="Loaded">Whether the file is loaded.</param>
/// <param name="Error">Why the file could not be loaded.</param>
public sealed record ReferencedFile(
    [property: Description("The index of the file in its list, from 0.")] int Index,
    [property: Description("The path as the level stores it; it can be relative to the level or hold variables such as $(LevelDirectory).")] string Path,
    [property: Description("Whether the file is loaded.")] bool Loaded,
    [property: Description("Why the file could not be loaded, or null.")] string? Error);

/// <summary>The paths of the level and of its game, made absolute.</summary>
/// <param name="Level">The level file.</param>
/// <param name="GameDirectory">The folder of the game.</param>
/// <param name="GameLevel">The compiled level file.</param>
/// <param name="GameExecutable">The executable of the game.</param>
/// <param name="ScriptDirectory">The folder of the scripts.</param>
/// <param name="LuaScript">The Lua script of the level.</param>
public sealed record LevelPaths(
    [property: Description("The level file (.prj2), or null when the level was never saved.")] string? Level,
    [property: Description("The folder of the game.")] string? GameDirectory,
    [property: Description("The file that the compile writes.")] string? GameLevel,
    [property: Description("The executable of the game, which a play test starts.")] string? GameExecutable,
    [property: Description("The folder of the scripts of the game.")] string? ScriptDirectory,
    [property: Description("The Lua script of the level (Tomb Engine), or null for another engine.")] string? LuaScript);

/// <summary>What <c>level.summary</c> answers: an overview of the level to start from.</summary>
/// <param name="Engine">The game version of the level.</param>
/// <param name="UnsavedChanges">Whether the level has changes that are not saved.</param>
/// <param name="Rooms">The number of rooms.</param>
/// <param name="MaxRooms">The number of room slots.</param>
/// <param name="FlipGroups">The flip groups in use.</param>
/// <param name="LaraRoom">The slot of the room that holds Lara.</param>
/// <param name="Objects">The number of objects of each kind.</param>
/// <param name="Paths">The paths of the level and its game.</param>
/// <param name="Wads">The wads.</param>
/// <param name="MoreWads">The number of wads left out.</param>
/// <param name="SoundCatalogs">The sound catalogs.</param>
/// <param name="MoreSoundCatalogs">The number of sound catalogs left out.</param>
/// <param name="Textures">The number of level textures.</param>
/// <param name="AnimatedTextureSets">The number of animated texture sets.</param>
/// <param name="ImportedGeometries">The number of imported geometry models.</param>
/// <param name="VolumeEventSets">The number of volume event sets.</param>
/// <param name="GlobalEventSets">The number of global event sets.</param>
/// <param name="DefaultAmbientLight">The ambient light of new rooms.</param>
/// <param name="DefaultLightQuality">The light quality of the lights that use the default.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record LevelSummaryResult(
    [property: Description("The game version that the level is built for: tR1 to tR5 (the classic games), tR1X to tR3X (TRX), trng (TRNG), trngce (TRNG Community Edition, which has every feature that this list calls TRNG) or tombEngine. It decides which objects, flags and commands the level supports.")] TRVersion.Game Engine,
    [property: Description("Whether the level has changes that are not saved.")] bool UnsavedChanges,
    [property: Description("The number of rooms, flip rooms included (rooms.list lists them).")] int Rooms,
    [property: Description("The number of room slots of the level; a level cannot have more rooms.")] int MaxRooms,
    [property: Description("The numbers of the flip groups that the flip rooms use, from the lowest.")] IReadOnlyList<int> FlipGroups,
    [property: Description("The slot of the room that holds Lara, or null when the level has no Lara object.")] int? LaraRoom,
    [property: Description("The number of objects of each kind in all the rooms, by kind; a kind that the level lacks is left out.")] IReadOnlyList<ObjectKindCount> Objects,
    [property: Description("The paths of the level and of its game, made absolute.")] LevelPaths Paths,
    [property: Description("The wads of the level, at most 200, in the order in which they are searched for an object.")] IReadOnlyList<ReferencedFile> Wads,
    [property: Description("The number of wads after the 200 listed.")] int MoreWads,
    [property: Description("The sound catalogs of the level, at most 200.")] IReadOnlyList<ReferencedFile> SoundCatalogs,
    [property: Description("The number of sound catalogs after the 200 listed.")] int MoreSoundCatalogs,
    [property: Description("The number of level textures (textures.list lists them).")] int Textures,
    [property: Description("The number of animated texture sets (textures.list lists them).")] int AnimatedTextureSets,
    [property: Description("The number of imported geometry models of the level.")] int ImportedGeometries,
    [property: Description("The number of volume event sets (eventSets.list lists them).")] int VolumeEventSets,
    [property: Description("The number of global event sets (eventSets.list lists them).")] int GlobalEventSets,
    [property: Description("The ambient light that new rooms get, each component from 0 to 2 where 1 is normal brightness.")] ColorValue DefaultAmbientLight,
    [property: Description("The light quality of the lights whose quality is default: low, medium or high.")] LightQuality DefaultLightQuality,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
