#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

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
/// <param name="X0">The first sector column.</param>
/// <param name="Z0">The first sector row.</param>
/// <param name="X1">The last sector column.</param>
/// <param name="Z1">The last sector row.</param>
public sealed record AddGhostBlocksArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The first sector column of the area.")] int X0,
    [property: Description("The first sector row of the area.")] int Z0,
    [property: Description("The last sector column of the area.")] int X1,
    [property: Description("The last sector row of the area.")] int Z1);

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
/// <param name="X0">The first sector column of the area.</param>
/// <param name="Z0">The first sector row of the area.</param>
/// <param name="X1">The last sector column of the area.</param>
/// <param name="Z1">The last sector row of the area.</param>
public sealed record SplitSectorObjectArguments(
    ObjectTarget Target,
    [property: Description("The first sector column of the area.")] int X0,
    [property: Description("The first sector row of the area.")] int Z0,
    [property: Description("The last sector column of the area.")] int X1,
    [property: Description("The last sector row of the area.")] int Z1);

/// <summary>The arguments of <c>objects.delete</c>.</summary>
/// <param name="Target">The object.</param>
public sealed record DeleteObjectArguments(ObjectTarget Target);

/// <summary>A color of three components from 0 to 1 (a component may exceed 1 for a light).</summary>
/// <param name="R">The red component.</param>
/// <param name="G">The green component.</param>
/// <param name="B">The blue component.</param>
public sealed record ColorValue(float R, float G, float B);

/// <summary>The arguments of <c>objects.color-static-meshes</c>.</summary>
/// <param name="Rooms">The slots of the rooms.</param>
/// <param name="Color">The color, or nothing for the ambient light of each room.</param>
public sealed record ColorStaticMeshesArguments(
    [property: Description("The slots of the rooms whose static meshes get the color.")] IReadOnlyList<int> Rooms,
    [property: Description("The color. Without it, each room gives its static meshes its own ambient light color.")] ColorValue? Color = null);
