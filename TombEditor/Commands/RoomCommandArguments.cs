#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>A flag or a state of a room that a command sets or toggles.</summary>
public enum RoomFlag
{
    /// <summary>The room is outside (wind, rain and snow fall in it).</summary>
    Outside,

    /// <summary>The room shows the sky.</summary>
    Skybox,

    /// <summary>The global lens flare is off in the room (TR4 and later).</summary>
    NoLensflare,

    /// <summary>The room is left out of the pathfinding of the game.</summary>
    NoPathfinding,

    /// <summary>The room is cold (TRNG and later).</summary>
    Cold,

    /// <summary>The room has no caustics when it is a water room (Tomb Engine).</summary>
    NoCaustics,

    /// <summary>The room hurts (TRNG and later).</summary>
    Damage,

    /// <summary>The position of the room is locked, so that it does not move.</summary>
    Locked,

    /// <summary>The room is hidden in the editor.</summary>
    Hidden
}

/// <summary>How a command rotates or mirrors rooms.</summary>
public enum RoomTransformation
{
    /// <summary>A quarter turn clockwise.</summary>
    RotateClockwise,

    /// <summary>A quarter turn counterclockwise.</summary>
    RotateCounterClockwise,

    /// <summary>A mirror on the X axis.</summary>
    MirrorX,

    /// <summary>A mirror on the Z axis.</summary>
    MirrorZ
}

/// <summary>The side of a room where a command creates a room.</summary>
public enum RoomSide
{
    /// <summary>Above the room, on the ceiling.</summary>
    Up,

    /// <summary>Below the room, on the floor.</summary>
    Down,

    /// <summary>On the side of the lower X.</summary>
    Left,

    /// <summary>On the side of the higher X.</summary>
    Right,

    /// <summary>On the side of the higher Z.</summary>
    Front,

    /// <summary>On the side of the lower Z.</summary>
    Back
}

/// <summary>The light effect of a room.</summary>
public enum RoomEffect
{
    /// <summary>No effect.</summary>
    None,

    /// <summary>The effect that the game gives the type of the room (water rooms shimmer).</summary>
    Default,

    /// <summary>Reflected light from the water.</summary>
    Reflection,

    /// <summary>A glow.</summary>
    Glow,

    /// <summary>Moving light; a flicker in TR2 and TR2X.</summary>
    Movement,

    /// <summary>A glow and moving light; a sunset in TR2 and TR2X.</summary>
    GlowAndMovement,

    /// <summary>Mist.</summary>
    Mist
}

/// <summary>The kind of the rooms that a command selects.</summary>
public enum RoomSelectionKind
{
    /// <summary>The rooms that show the sky.</summary>
    Sky,

    /// <summary>The water rooms.</summary>
    Water,

    /// <summary>The rooms that are outside.</summary>
    Outside,

    /// <summary>The quicksand rooms.</summary>
    Quicksand
}

/// <summary>What a command of the group answers when it made one room, or selected one: the slot of the room.</summary>
/// <param name="Room">The slot of the room in the level.</param>
public sealed record RoomResult(int Room);

/// <summary>What a command of the group answers when it changed or selected several rooms: their slots.</summary>
/// <param name="Rooms">The slots of the rooms in the level.</param>
public sealed record RoomsResult(IReadOnlyList<int> Rooms);

/// <summary>What <c>rooms.split</c> answers: the new room, and the new flip room when the room that was split has a flip room.</summary>
/// <param name="Room">The slot of the new room in the level.</param>
/// <param name="FlipRoom">The slot of the new flip room, or <see langword="null"/> when the room has no flip room.</param>
public sealed record SplitRoomResult(int Room, int? FlipRoom);

/// <summary>What <c>rooms.set-flag</c> answers: the room and the value that the flag has now.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Value">Whether the flag is on now.</param>
public sealed record RoomFlagResult(int Room, bool Value);

/// <summary>What <c>rooms.delete</c> answers: the slots that were emptied and the number of triggers in other rooms that were removed with the rooms.</summary>
/// <param name="Rooms">The slots of the deleted rooms, with those of their flip rooms.</param>
/// <param name="TriggersRemoved">The number of triggers in other rooms that pointed at the rooms and were removed.</param>
public sealed record DeleteRoomsResult(IReadOnlyList<int> Rooms, int TriggersRemoved);

/// <summary>The arguments of the commands that take one room: <c>rooms.get</c>, <c>rooms.duplicate</c> and <c>rooms.switch-flip</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
public sealed record RoomArguments(
    [property: Description("The slot of the room in the level.")] int Room);

/// <summary>The arguments of the commands that take rooms: <c>rooms.select-connected</c>.</summary>
/// <param name="Rooms">The slots of the rooms in the level.</param>
public sealed record RoomsArguments(
    [property: Description("The slots of the rooms in the level.")] int[] Rooms);

/// <summary>The arguments of <c>rooms.add</c>.</summary>
/// <param name="Slot">The slot for the new room, which must be free, or <see langword="null"/> for the first free slot.</param>
public sealed record AddRoomArguments(
    [property: Description("The slot for the new room, which must be free; without it the first free slot.")] int? Slot = null);

/// <summary>The arguments of <c>rooms.delete</c>.</summary>
/// <param name="Rooms">The slots of the rooms to delete; their flip rooms go with them.</param>
public sealed record DeleteRoomsArguments(
    [property: Description("The slots of the rooms to delete. Their flip rooms are deleted too, and so are the triggers that point at them.")] int[] Rooms);

/// <summary>The arguments of <c>rooms.move</c>.</summary>
/// <param name="Rooms">The slots of the rooms to move; their flip rooms move with them.</param>
/// <param name="X">The distance on X, in sectors.</param>
/// <param name="Y">The distance up, in units (256 is one click); negative moves down. At most 262144.</param>
/// <param name="Z">The distance on Z, in sectors.</param>
/// <param name="VisualOffset">Whether a height that is not whole clicks is wanted for its looks in an engine that collides at whole clicks.</param>
public sealed record MoveRoomsArguments(
    [property: Description("The slots of the rooms to move. Their flip rooms move with them.")] int[] Rooms,
    [property: Description("The distance on X, in sectors; at most 1024.")] int X = 0,
    [property: Description("The distance up, in units (256 is one click); negative moves down; at most 262144.")] int Y = 0,
    [property: Description("The distance on Z, in sectors; at most 1024.")] int Z = 0,
    [property: Description(WholeClicks.OffsetDescription)] bool VisualOffset = false);

/// <summary>The arguments of <c>rooms.transform</c>.</summary>
/// <param name="Rooms">The slots of the rooms to rotate or mirror together.</param>
/// <param name="Transformation">What to do with them.</param>
/// <param name="RemoveOutsidePortals">Whether to remove the portals that lead to rooms that are not in <paramref name="Rooms"/>; without it such a portal refuses the command.</param>
public sealed record TransformRoomsArguments(
    [property: Description("The slots of the rooms to rotate or mirror together.")] int[] Rooms,
    [property: Description("What to do with the rooms: rotateClockwise, rotateCounterClockwise, mirrorX or mirrorZ.")] RoomTransformation Transformation,
    [property: Description("Whether to remove the portals that lead to rooms outside the given rooms; without it such a portal refuses the command.")] bool RemoveOutsidePortals = false);

/// <summary>The arguments of <c>rooms.merge</c>.</summary>
/// <param name="Rooms">The slots of the rooms to merge; the first one is kept and takes the sectors of the others.</param>
/// <param name="AllowOverlap">Whether to go on when the rooms overlap; they are then taken in the order of the list.</param>
/// <param name="AllowOversize">Whether to go on when the merged room is bigger than the engine allows.</param>
public sealed record MergeRoomsArguments(
    [property: Description("The slots of the rooms to merge. The first one is kept and takes the sectors of the others; the rooms are taken in this order where they overlap.")] int[] Rooms,
    [property: Description("Whether to go on when the rooms overlap.")] bool AllowOverlap = false,
    [property: Description("Whether to go on when the merged room is bigger than the engine allows.")] bool AllowOversize = false);

/// <summary>The arguments of <c>rooms.split</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to split off, in the coordinates of the room; the new room takes one more sector around them, within the room.</param>
public sealed record SplitRoomArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to split off, in the coordinates of the room. The new room takes one more sector around them, within the room.")] SectorRect Area);

/// <summary>The arguments of <c>rooms.crop</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors that the room keeps, with the border wall sectors around them, in the coordinates of the room before the crop.</param>
/// <param name="UseFloor">Whether border wall sectors that end up inside the cropped room become floor sectors or walls, as <c>rooms.resize</c> fills new sectors.</param>
/// <param name="RemoveOutside">Whether to go on when the crop deletes portals on a side or triggers; without it the command is refused then.</param>
public sealed record CropRoomArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors that the room keeps, with the border wall sectors around them, in the coordinates of the room before the crop. At least 3 by 3.")] SectorRect Area,
    [property: Description("Whether border wall sectors that end up inside the cropped room become floor sectors (true) or walls (false, the default), as useFloor of rooms.resize fills new sectors. The area lies within the room, so the old border walls on its edges stay border walls; only border wall sectors inside the area change.")] bool UseFloor = false,
    [property: Description("Whether to go on when the crop deletes portals on a side or triggers; without it the command is refused then.")] bool RemoveOutside = false);

/// <summary>The arguments of <c>rooms.resize</c>: how far each side of the room moves, in sectors. A side that is left out stays.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="West">How far the side of the lower X moves outwards; negative moves it inwards.</param>
/// <param name="East">How far the side of the higher X moves outwards.</param>
/// <param name="South">How far the side of the lower Z moves outwards.</param>
/// <param name="North">How far the side of the higher Z moves outwards.</param>
/// <param name="UseFloor">Whether the new sectors become floor sectors instead of walls.</param>
/// <param name="AllowOversized">Whether the room may become larger than the engine takes.</param>
/// <param name="RemoveOutside">Whether to go on when the resize deletes portals on a side or triggers.</param>
public sealed record ResizeRoomArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("How many sectors the west side (the lower X) moves outwards; a negative number moves it inwards and cuts the sectors off.")] int West = 0,
    [property: Description("How many sectors the east side (the higher X) moves outwards; negative moves it inwards.")] int East = 0,
    [property: Description("How many sectors the south side (the lower Z) moves outwards; negative moves it inwards.")] int South = 0,
    [property: Description("How many sectors the north side (the higher Z) moves outwards; negative moves it inwards.")] int North = 0,
    [property: Description("Whether the new sectors, and the old border walls that end up inside the room, become floor sectors (true, the default: Fill new sectors with floor of the window) or walls (false). New floor sectors lie at the lowest floor and the highest ceiling of the room.")] bool UseFloor = true,
    [property: Description("Whether the room may become larger than the engine of the level takes on a side (Allow oversized rooms of the window), up to 255 sectors; the game may not load such a room.")] bool AllowOversized = false,
    [property: Description("Whether to go on when the resize deletes portals on a side or triggers that lie outside the new area; without it the command is refused then.")] bool RemoveOutside = false);

/// <summary>What <c>rooms.resize</c> answers.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="SizeX">The size of the room along X after the resize.</param>
/// <param name="SizeZ">The size of the room along Z after the resize.</param>
/// <param name="ShiftX">How far the sector coordinates of the room moved along X.</param>
/// <param name="ShiftZ">How far the sector coordinates of the room moved along Z.</param>
/// <param name="Oversized">Whether the room is larger than the engine takes.</param>
public sealed record RoomResizeResult(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The size of the room along X, in sectors with the border walls.")] int SizeX,
    [property: Description("The size of the room along Z, in sectors with the border walls.")] int SizeZ,
    [property: Description("How many sectors the sector coordinates of the room moved along X: a sector that was at x is now at x + shiftX (the west side grew by shiftX). Read rooms.get, sectors.get and objects.list again with the new coordinates.")] int ShiftX,
    [property: Description("How many sectors the sector coordinates of the room moved along Z: a sector that was at z is now at z + shiftZ.")] int ShiftZ,
    [property: Description("Whether the room is now larger than the engine of the level takes on a side (only with allowOversized).")] bool Oversized);

/// <summary>The arguments of <c>rooms.create-adjoining</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Side">Where the new room is.</param>
/// <param name="Area">The sectors of the room that the new room connects to, or <see langword="null"/> for all of them.</param>
/// <param name="Depth">The size of the new room away from the room: for up and down a whole number of clicks in units (default 3072, at most 16384), for the sides sectors (default 12, at most 29, or 253 in Tomb Engine).</param>
public sealed record CreateAdjoiningRoomArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("Where the new room is: up, down, left (lower X), right (higher X), front (higher Z) or back (lower Z).")] RoomSide Side,
    [property: Description("The sectors of the room that the new room connects to; without it all of them. A room at a side must touch the border of the room.")] SectorRect? Area = null,
    [property: Description("The size of the new room away from the room: for up and down a whole number of clicks in units (default 3072, at most 16384), for the sides sectors (default 12, at most 29, or 253 in Tomb Engine).")] int? Depth = null);

/// <summary>The arguments of <c>rooms.set-flag</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Flag">The flag.</param>
/// <param name="Value">The value that the flag gets, or <see langword="null"/> to toggle it.</param>
public sealed record SetRoomFlagArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The flag: outside, skybox, noLensflare, noPathfinding, cold, noCaustics, damage, locked or hidden.")] RoomFlag Flag,
    [property: Description("The value that the flag gets; without it the flag is toggled.")] bool? Value = null);

/// <summary>The arguments of <c>rooms.rename</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Name">The new name.</param>
public sealed record RenameRoomArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The new name of the room.")] string Name);

/// <summary>The arguments of <c>rooms.edit</c>: every value is optional, and a value that is left out stays as it is.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Type">The type of the room.</param>
/// <param name="TypeStrength">The strength of a rain or snow room.</param>
/// <param name="Effect">The light effect.</param>
/// <param name="EffectStrength">The strength of the light effect.</param>
/// <param name="LightInterpolation">How the light of the room is interpolated.</param>
/// <param name="Reverberation">The reverb preset.</param>
/// <param name="Tags">The tags, which replace the tags of the room.</param>
public sealed record EditRoomArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The type of the room: normal, water, quicksand (TR3, TRX, TRNG and Tomb Engine), rain or snow (TRNG only; Tomb Engine sets rain and snow by triggers or the script). A type that the game version of the level lacks is refused. A new type starts at strength 0 unless typeStrength is given.")] RoomType? Type = null,
    [property: Description("The strength of a rain or snow room, from 0 (the room options panel shows 1) to 3 (shown as 4). Other types have no strength: only 0 is taken.")] int? TypeStrength = null,
    [property: Description("The light effect of the room: none, default, reflection, glow, movement (flicker in TR2 and TR2X), glowAndMovement (sunset in TR2 and TR2X) or mist. TR1 and TR1X rooms have none, so it is refused there.")] RoomEffect? Effect = null,
    [property: Description("The strength of the light effect, from 0 (weakest) to 4 (strongest), as the room options panel shows it. Refused in TR1 and TR1X.")] int? EffectStrength = null,
    [property: Description("How the game blends the light of the room across its faces: default, interpolate or noInterpolate (the portal shade of the room options panel).")] RoomLightInterpolationMode? LightInterpolation = null,
    [property: Description("The number of the reverb preset (TR3 and later): 0 none, 1 small, 2 medium, 3 large, 4 pipe (TRX plays it as large); in a TR4 or TRNG level with the extra reverb presets of the level settings on, 0 none and 1 to 46 the presets in the order of the room options panel (1 default, 2 generic, 3 padded cell, ... 30 plate, 31 to 46 custom 1 to 16). rooms.get reads it back.")] int? Reverberation = null,
    [property: Description("The tags of the room, which replace the tags it has; an empty list removes them all. Each tag is one word without spaces and is stored in lower case. rooms.list and rooms.get read them back.")] IReadOnlyList<string>? Tags = null);

/// <summary>What <c>rooms.edit</c> answers: the room as <c>rooms.get</c> reads it after the edit, and the values that changed.</summary>
/// <param name="Room">The room after the edit.</param>
/// <param name="Changed">The names of the arguments whose value changed.</param>
public sealed record RoomEditResult(
    [property: Description("The room after the edit, as rooms.get reads it.")] RoomDetailsResult Room,
    [property: Description("The names of the values that changed (type, typeStrength, effect, effectStrength, lightInterpolation, reverberation, tags); empty when the room already had every value given, and then no undo step was made.")] IReadOnlyList<string> Changed);

/// <summary>The arguments of <c>rooms.select-where</c>.</summary>
/// <param name="Kind">The kind of the rooms to select.</param>
public sealed record SelectRoomsWhereArguments(
    [property: Description("The kind of the rooms: sky, water, outside or quicksand.")] RoomSelectionKind Kind);

/// <summary>The arguments of <c>rooms.select-by-tags</c>.</summary>
/// <param name="Tags">The tags to look for.</param>
/// <param name="All">Whether a room needs all the tags; otherwise one is enough.</param>
public sealed record SelectRoomsByTagsArguments(
    [property: Description("The tags to look for.")] string[] Tags,
    [property: Description("Whether a room needs all the tags; otherwise one is enough.")] bool All = false);

/// <summary>The flip relation of a room, as <c>rooms.list</c> answers it.</summary>
/// <param name="Partner">The slot of the other room of the pair: the flip room of a base room, or the base room of a flip room; <see langword="null"/> when that room is not in the level.</param>
/// <param name="IsFlipRoom">Whether the room is the flip room (the one shown when the flip map is on), not the base room.</param>
/// <param name="Group">The number of the flip group of the pair, or <see langword="null"/> when it has none.</param>
public sealed record RoomFlipInfo(
    [property: Description("The slot of the other room of the pair: the flip room of a base room, or the base room of a flip room. Null when that room is not in the level.")] int? Partner,
    [property: Description("Whether the room is the flip room (the one shown when the flip map is on), not the base room.")] bool IsFlipRoom,
    [property: Description("The number of the flip group of the pair, or null when it has none.")] int? Group);

/// <summary>A room as <c>rooms.list</c> answers it.</summary>
/// <param name="Slot">The slot of the room in the level: the address that the other commands use.</param>
/// <param name="Name">The name of the room.</param>
/// <param name="X">The X position of the room, in sectors.</param>
/// <param name="Y">The Y position of the room, in units.</param>
/// <param name="Z">The Z position of the room, in sectors.</param>
/// <param name="SizeX">The size of the room along X, in sectors.</param>
/// <param name="SizeZ">The size of the room along Z, in sectors.</param>
/// <param name="Flags">The flags that are on, the same flags that <c>rooms.set-flag</c> sets.</param>
/// <param name="Flip">The flip relation, or <see langword="null"/> for a room that has no flip room.</param>
/// <param name="Tags">The tags of the room.</param>
public sealed record RoomSummary(
    [property: Description("The slot of the room in the level: the address that the other commands use.")] int Slot,
    [property: Description("The name of the room.")] string Name,
    [property: Description("The X position of the room, in sectors.")] int X,
    [property: Description("The Y position of the room, in units (256 per click). The heights that sectors.get answers are relative to it.")] int Y,
    [property: Description("The Z position of the room, in sectors.")] int Z,
    [property: Description("The size of the room along X, in sectors.")] int SizeX,
    [property: Description("The size of the room along Z, in sectors.")] int SizeZ,
    [property: Description("The flags that are on: the flags that rooms.set-flag sets.")] IReadOnlyList<RoomFlag> Flags,
    [property: Description("The flip relation, or null for a room that has no flip room.")] RoomFlipInfo? Flip,
    [property: Description("The tags of the room.")] IReadOnlyList<string> Tags);

/// <summary>What <c>rooms.list</c> answers: every room of the level, in the order of the slots.</summary>
/// <param name="Rooms">The rooms.</param>
public sealed record RoomListResult(IReadOnlyList<RoomSummary> Rooms);

/// <summary>What <c>rooms.get</c> answers: one room with its environment, its height range and its portals.</summary>
/// <param name="Room">The room as <c>rooms.list</c> shows it, with its flip relation.</param>
/// <param name="Type">The type of the room.</param>
/// <param name="TypeStrength">The strength of the rain or snow.</param>
/// <param name="AmbientLight">The ambient light.</param>
/// <param name="Effect">The light effect.</param>
/// <param name="EffectStrength">The strength of the light effect.</param>
/// <param name="LightInterpolation">How the light of the room is interpolated.</param>
/// <param name="Reverberation">The reverb preset.</param>
/// <param name="LowestFloor">The lowest floor corner, in units.</param>
/// <param name="HighestCeiling">The highest ceiling corner, in units.</param>
/// <param name="Portals">The portals of the room.</param>
/// <param name="ObjectCount">The number of objects in the object list of the room.</param>
/// <param name="ObjectsFingerprint">The fingerprint of the object list of the room.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record RoomDetailsResult(
    [property: Description("The room as rooms.list shows it: slot, name, position (X and Z in sectors, Y in units), size in sectors, flags, flip relation and tags.")] RoomSummary Room,
    [property: Description("The type of the room: normal, rain, snow, water or quicksand.")] RoomType Type,
    [property: Description("The strength of the rain or the snow (TRNG), from 0.")] int TypeStrength,
    [property: Description("The ambient light of the room, each component from 0 to 2 where 1 is normal brightness.")] ColorValue AmbientLight,
    [property: Description("The light effect of the room: none, default, reflection, glow, movement (flicker in TR2 and TR2X), glowAndMovement (sunset in TR2 and TR2X) or mist.")] RoomEffect Effect,
    [property: Description("The strength of the light effect, from 0 (weakest) to 4 (strongest), as the room options panel shows it.")] int EffectStrength,
    [property: Description("How the game blends the light of the room: default, interpolate or noInterpolate.")] RoomLightInterpolationMode LightInterpolation,
    [property: Description("The number of the reverb preset of the room: 0 none, 1 small, 2 medium, 3 large, 4 pipe (TRX plays it as large); with the FLEP reverb presets of the level settings, the numbers from 1 to 30 name the presets in the order of the room options panel (1 default, 2 generic, 3 padded cell, ... 30 plate).")] int Reverberation,
    [property: Description("The height of the lowest floor corner of the room, in units (256 per click), relative to the y of the room.")] int LowestFloor,
    [property: Description("The height of the highest ceiling corner of the room, in units, relative to the y of the room.")] int HighestCeiling,
    [property: Description("The portals of the room, in the order of the object list: each with its address, its sectors, its direction, the slot of the room it leads to and its faces.")] IReadOnlyList<PortalEntry> Portals,
    [property: Description("The number of objects in the object list of the room (objects.list lists them).")] int ObjectCount,
    [property: Description("The fingerprint of the object list of the room, as objects.list gives it.")] string ObjectsFingerprint,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
