#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The address of an object: either the room slot, the index in the object list of the room and the fingerprint of that list (all three, from <c>objects.list</c>), or the script id, or the Lua name.
/// A script id or a Lua name names the object for good, so it needs no fingerprint; an index can name another object after an add or a delete, so the fingerprint guards it.
/// </summary>
/// <param name="Room">The slot of the room in the room list of the level.</param>
/// <param name="Index">The index of the object in the object list of the room.</param>
/// <param name="Fingerprint">The fingerprint of the object list of the room, as <c>objects.list</c> gave it; a command refuses when the list changed since.</param>
/// <param name="ScriptId">The script id of the object, instead of the room, the index and the fingerprint.</param>
/// <param name="LuaName">The Lua name of the object, instead of the room, the index and the fingerprint.</param>
public sealed record ObjectTarget(
    [property: Description("The slot of the room. Give it with index and fingerprint.")] int? Room = null,
    [property: Description("The index of the object in the object list of the room. Give it with room and fingerprint.")] int? Index = null,
    [property: Description("The fingerprint that objects.list returned for the room. The command refuses when the object list changed since.")] string? Fingerprint = null,
    [property: Description("The script id of the object. Needs no room, index or fingerprint.")] uint? ScriptId = null,
    [property: Description("The Lua name of the object. Needs no room, index or fingerprint.")] string? LuaName = null);

/// <summary>The axes around which an object turns.</summary>
public enum ObjectRotationAxis
{
    /// <summary>The vertical axis (turns the object left or right).</summary>
    Y,

    /// <summary>The horizontal axis (tilts the object up or down).</summary>
    X,

    /// <summary>The axis along the view direction (rolls the object).</summary>
    Roll
}

/// <summary>The kinds of object that <c>objects.add</c> places.</summary>
public enum AddableObjectKind
{
    /// <summary>A camera.</summary>
    Camera,

    /// <summary>A flyby camera.</summary>
    FlybyCamera,

    /// <summary>A room sprite (only in the early games).</summary>
    Sprite,

    /// <summary>A sink.</summary>
    Sink,

    /// <summary>A memo.</summary>
    Memo,

    /// <summary>A ghost block.</summary>
    GhostBlock,

    /// <summary>A sound source.</summary>
    SoundSource,

    /// <summary>A box volume (Tomb Engine only).</summary>
    BoxVolume,

    /// <summary>A sphere volume (Tomb Engine only).</summary>
    SphereVolume,

    /// <summary>A moveable of the wads of the level.</summary>
    Moveable,

    /// <summary>A static mesh of the wads of the level.</summary>
    Static
}

/// <summary>The arguments of <c>objects.list</c>.</summary>
/// <param name="Room">The slot of the room.</param>
public sealed record ListObjectsArguments(
    [property: Description("The slot of the room in the room list of the level.")] int Room);

/// <summary>The arguments of <c>objects.get</c>.</summary>
/// <param name="Target">The object.</param>
public sealed record GetObjectArguments(
    [property: Description("The object: its room, index and fingerprint from objects.list or another list, or its script id, or its Lua name.")] ObjectTarget Target);

/// <summary>The arguments of <c>objects.rotate</c>.</summary>
/// <param name="Target">The object.</param>
/// <param name="Axis">The axis.</param>
/// <param name="Degrees">The angle to add, in degrees.</param>
public sealed record RotateObjectArguments(
    ObjectTarget Target,
    [property: Description("The axis: y, x or roll.")] ObjectRotationAxis Axis,
    [property: Description("The angle to add to the current rotation, in degrees.")] float Degrees);

/// <summary>The arguments of <c>objects.move</c>.</summary>
/// <param name="Target">The object.</param>
/// <param name="X">The distance along x, in world units (1024 units are a sector).</param>
/// <param name="Y">The distance upwards, in world units.</param>
/// <param name="Z">The distance along z, in world units.</param>
public sealed record MoveObjectArguments(
    ObjectTarget Target,
    [property: Description("The distance along x, in world units. A sector is 1024 units.")] float X = 0.0f,
    [property: Description("The distance upwards, in world units.")] float Y = 0.0f,
    [property: Description("The distance along z, in world units.")] float Z = 0.0f);

/// <summary>The arguments of <c>objects.move-to-room</c>.</summary>
/// <param name="Target">The object.</param>
/// <param name="Room">The slot of the room that receives the object.</param>
public sealed record MoveObjectToRoomArguments(
    ObjectTarget Target,
    [property: Description("The slot of the room that receives the object.")] int Room);

/// <summary>The arguments of <c>objects.rename</c>.</summary>
/// <param name="Target">The object.</param>
/// <param name="Name">The new Lua name; empty clears it.</param>
public sealed record RenameObjectArguments(
    ObjectTarget Target,
    [property: Description("The new Lua name. An empty name clears it. The name must be free in the level.")] string Name);

/// <summary>The arguments of <c>objects.add</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
/// <param name="Kind">The kind of object.</param>
/// <param name="ItemId">The id of the moveable or static mesh, for those kinds.</param>
/// <param name="After">For a flyby camera: the flyby camera that the new one follows in its sequence.</param>
public sealed record AddObjectArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector column in the room, from 0.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z,
    [property: Description("The kind of object.")] AddableObjectKind Kind,
    [property: Description("The id of the moveable or static mesh in the wads of the level. Needed for the kinds moveable and static.")] int? ItemId = null,
    [property: Description("For a flyby camera: the flyby camera that the new one follows in its sequence.")] ObjectTarget? After = null);

/// <summary>The arguments of <c>objects.add-ghost-blocks</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors that get a ghost block, in the coordinates of the room.</param>
public sealed record AddGhostBlocksArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors that get a ghost block, in the coordinates of the room.")] SectorRect Area);

/// <summary>The arguments of <c>objects.move-lara</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
public sealed record MoveLaraArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector column in the room, from 0.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z);

/// <summary>The arguments of <c>objects.assign-script-id</c>.</summary>
/// <param name="Target">The object.</param>
public sealed record AssignScriptIdArguments(ObjectTarget Target);

/// <summary>The arguments of <c>objects.split-sector-object</c>.</summary>
/// <param name="Target">The sector based object.</param>
/// <param name="Area">The sectors that the part gets, in the coordinates of the room of the object.</param>
public sealed record SplitSectorObjectArguments(
    ObjectTarget Target,
    [property: Description("The sectors that the part gets, in the coordinates of the room of the object.")] SectorRect Area);

/// <summary>The arguments of <c>objects.delete</c>.</summary>
/// <param name="Target">The object.</param>
public sealed record DeleteObjectArguments(ObjectTarget Target);

/// <summary>A color of three components from 0 to 1 (a component may exceed 1 for a light).</summary>
/// <param name="R">The red component.</param>
/// <param name="G">The green component.</param>
/// <param name="B">The blue component.</param>
public sealed record ColorValue(
    [property: Description("The red component, from 0; 1 is the full color, and a light or a tint can go up to 2.")] float R,
    [property: Description("The green component, from 0; 1 is the full color.")] float G,
    [property: Description("The blue component, from 0; 1 is the full color.")] float B);

/// <summary>The arguments of <c>objects.color-static-meshes</c>.</summary>
/// <param name="Rooms">The slots of the rooms.</param>
/// <param name="Color">The color, or nothing for the ambient light of each room.</param>
public sealed record ColorStaticMeshesArguments(
    [property: Description("The slots of the rooms whose static meshes get the color.")] IReadOnlyList<int> Rooms,
    [property: Description("The color. Without it, each room gives its static meshes its own ambient light color.")] ColorValue? Color = null);

/// <summary>The arguments of <c>objects.edit</c>: the object, and the values to give it. Every value is optional, and a value that is left out stays as it is.</summary>
/// <param name="Target">The object.</param>
/// <param name="Ocb">The OCB of a moveable or a static mesh.</param>
/// <param name="CodeBits">The activation code bits of a moveable.</param>
/// <param name="Invisible">Whether a moveable starts invisible.</param>
/// <param name="ClearBody">Whether the body of a moveable is cleared when it dies (no reflection in Tomb Engine).</param>
/// <param name="Color">The tint of a moveable or a static mesh.</param>
/// <param name="Scale">The scale of a static mesh (Tomb Engine).</param>
/// <param name="SoundId">The sound of a sound source, by its id.</param>
/// <param name="SoundName">The sound of a sound source, by its name.</param>
/// <param name="PlayMode">When a sound source plays.</param>
/// <param name="SpriteSequence">The sprite sequence of a room sprite.</param>
/// <param name="SpriteFrame">The frame of a room sprite.</param>
/// <param name="Text">The text of a memo.</param>
/// <param name="AlwaysDisplay">Whether the editor always shows the text of a memo.</param>
/// <param name="Opacity">The faces of a portal.</param>
/// <param name="Mirror">Whether a portal is a classic mirror (Tomb Engine).</param>
public sealed record EditObjectArguments(
    [property: Description("The object: its room, index and fingerprint from objects.list, or its script id, or its Lua name.")] ObjectTarget Target,
    [property: Description("Moveable (TR4 and later) or static mesh (TRNG only, where it holds the flags of the static mesh): the OCB, from -32768 to 32767. Its meaning depends on the object.")] int? Ocb = null,
    [property: Description("Moveable: the five activation code bits as a number from 0 to 31 (bit 0 is the first switch; 31 means active from the start).")] int? CodeBits = null,
    [property: Description("Moveable: whether it starts invisible.")] bool? Invisible = null,
    [property: Description("Moveable: whether its body is cleared when it dies; in Tomb Engine this flag means no reflection.")] bool? ClearBody = null,
    [property: Description("Moveable or static mesh: the tint, each component from 0 to 2 where 1 is the color of the model. Refused for a model that the game cannot tint (its meshes are lit by normals in the classic engines); Tomb Engine tints every moveable and static mesh.")] ColorValue? Color = null,
    [property: Description("Static mesh in Tomb Engine: the scale, greater than 0, where 1 is the size of the model. Other versions have no scale of their own (TRNG keeps it in the OCB flags).")] float? Scale = null,
    [property: Description("Sound source: the id of the sound, as the sound catalogs of the level number it. Give soundId or soundName, not both.")] int? SoundId = null,
    [property: Description("Sound source: the name of the sound in the sound catalogs of the level, case ignored, instead of its id.")] string? SoundName = null,
    [property: Description("Sound source: when it plays: always, onlyInBaseRoom (flip maps off), onlyInAlternateRoom (flip maps on) or automatic.")] SoundSourcePlayMode? PlayMode = null,
    [property: Description("Room sprite (TR1 and TR2): the sprite sequence, as the wads of the level number it. A new sequence starts at frame 0 unless spriteFrame is given.")] int? SpriteSequence = null,
    [property: Description("Room sprite: the frame in its sequence, from 0.")] int? SpriteFrame = null,
    [property: Description("Memo: the text.")] string? Text = null,
    [property: Description("Memo: whether the editor always shows the text, not only when the memo is selected.")] bool? AlwaysDisplay = null,
    [property: Description("Portal: its faces: none (an open portal), solidFaces (drawn and not passable, Toggle opacity 1) or traversableFaces (drawn and passable, for water surfaces and the like, Toggle opacity 2). Like the Toggle opacity commands it changes this side of the portal only; the portal of the other room keeps its faces, so set it too when both sides should match.")] PortalOpacity? Opacity = null,
    [property: Description("Portal in Tomb Engine: whether it is a classic mirror, as Toggle classic portal mirror sets it.")] bool? Mirror = null);

/// <summary>Where <c>objects.duplicate</c> puts one copy.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
/// <param name="Height">The height above the floor.</param>
public sealed record DuplicatePlacement(
    [property: Description("The slot of the room that receives the copy.")] int Room,
    [property: Description("The sector column in the room, from 0.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z,
    [property: Description("The height of the copy above the middle of the floor of the sector, in world units (256 units are a click); 0 puts it on the floor, as Stamp does.")] float Height = 0.0f);

/// <summary>The arguments of <c>objects.duplicate</c>.</summary>
/// <param name="Target">The object to copy.</param>
/// <param name="Placements">Where the copies go.</param>
public sealed record DuplicateObjectArguments(
    [property: Description("The object to copy: its room, index and fingerprint from objects.list, or its script id, or its Lua name. It must be an object with a position (not a portal, a trigger or a ghost block).")] ObjectTarget Target,
    [property: Description("Where the copies go, one copy for each placement, at most 64.")] IReadOnlyList<DuplicatePlacement> Placements)
{
    /// <summary>The most placements of one call.</summary>
    public const int MaxPlacements = 64;
}

/// <summary>The kinds of object that <c>objects.replace</c> replaces.</summary>
public enum ReplaceableItemKind
{
    /// <summary>Moveables.</summary>
    Moveable,

    /// <summary>Static meshes.</summary>
    Static
}

/// <summary>The arguments of <c>objects.replace</c>.</summary>
/// <param name="Kind">Whether moveables or static meshes are replaced.</param>
/// <param name="From">The id of the item that is replaced.</param>
/// <param name="To">The id of the item that takes its place.</param>
/// <param name="Rooms">The rooms to replace in, or all rooms.</param>
/// <param name="Ocb">The OCB that an object must have to be replaced, or any.</param>
public sealed record ReplaceObjectsArguments(
    [property: Description("Whether moveables or static meshes are replaced.")] ReplaceableItemKind Kind,
    [property: Description("The id of the moveable or static mesh that is replaced, as objects.get and placeables.list give it.")] int From,
    [property: Description("The id of the moveable or static mesh that takes its place.")] int To,
    [property: Description("The slots of the rooms to replace in; every room when left out.")] IReadOnlyList<int>? Rooms = null,
    [property: Description("Replace only the objects that have this OCB (the search of Search and replace objects by id and OCB); any OCB when left out. For static meshes only in TRNG, where they have an OCB.")] int? Ocb = null);
