#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace TombEditor.Commands.Objects;

/// <summary>A position in world units.</summary>
/// <param name="X">The x coordinate.</param>
/// <param name="Y">The y coordinate (up).</param>
/// <param name="Z">The z coordinate.</param>
public sealed record ObjectPosition(
    [property: Description("The x coordinate, in world units relative to the room (1024 units are a sector).")] float X,
    [property: Description("The height, in world units relative to the y of the room (256 units are a click); up is positive.")] float Y,
    [property: Description("The z coordinate, in world units relative to the room.")] float Z);

/// <summary>An area of sectors of a room, borders included.</summary>
/// <param name="X0">The first sector column.</param>
/// <param name="Z0">The first sector row.</param>
/// <param name="X1">The last sector column.</param>
/// <param name="Z1">The last sector row.</param>
public sealed record SectorArea(
    [property: Description("The first sector column, in the sectors of the room.")] int X0,
    [property: Description("The first sector row, in the sectors of the room.")] int Z0,
    [property: Description("The last sector column, included.")] int X1,
    [property: Description("The last sector row, included.")] int Z1);

/// <summary>An object of a room as <c>objects.list</c> shows it.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Index">The index of the object in the object list of the room.</param>
/// <param name="Kind">The kind: the type of the object, in camel case (moveable, static, light, camera, portal, trigger, ghostBlock and so on).</param>
/// <param name="Description">The words that the editor uses for the object.</param>
/// <param name="Position">The position of an object that has one, or nothing for a sector based object.</param>
/// <param name="Area">The sectors of a sector based object (a portal, a trigger, a ghost block), or nothing.</param>
/// <param name="ScriptId">The script id, where the object has one.</param>
/// <param name="LuaName">The Lua name, where the object has one.</param>
/// <param name="Missing">Whether the object is missing: a moveable or a static mesh that the wads of the level lack, or an imported geometry without a model.</param>
public sealed record ObjectSummary(
    [property: Description("The slot of the room of the object.")] int Room,
    [property: Description("The index of the object in the object list of the room, as objects.list gives it.")] int Index,
    [property: Description("The kind of the object: moveable, static, light, camera, flybyCamera, sink, soundSource, sprite, memo, importedGeometry, boxVolume, sphereVolume, portal, trigger or ghostBlock.")] string Kind,
    [property: Description("The words that the editor uses for the object.")] string Description,
    [property: Description("The position of the object in world units relative to the room, or null for a portal, a trigger or a ghost block.")] ObjectPosition? Position,
    [property: Description("The sectors of a portal, a trigger or a ghost block, or null for an object with a position.")] SectorArea? Area,
    [property: Description("The script id of the object, or null when it has none.")] uint? ScriptId,
    [property: Description("The Lua name of the object, or null when it has none.")] string? LuaName,
    [property: Description("Whether the object is missing: a moveable or a static mesh that the wads of the level lack, or an imported geometry without a model.")] bool Missing);

/// <summary>The answer of <c>objects.list</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Fingerprint">The fingerprint of the object list of the room: a command that addresses an object by its index takes it and refuses when the list changed.</param>
/// <param name="Objects">The objects, in the order of their indexes: the objects with a position first, then portals, triggers and ghost blocks.</param>
public sealed record ObjectListResult(int Room, string Fingerprint, IReadOnlyList<ObjectSummary> Objects);

/// <summary>The answer of a command that changed or added one object.</summary>
/// <param name="Object">The object after the change (its room and index may have changed).</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room after the change, so that the next command needs no new list.</param>
public sealed record ObjectResult(ObjectSummary Object, string Fingerprint);

/// <summary>The answer of <c>objects.delete</c>.</summary>
/// <param name="Room">The slot of the room that held the object.</param>
/// <param name="Fingerprint">The fingerprint of the object list of that room after the delete.</param>
/// <param name="RemovedTriggers">The number of triggers that pointed at the object and went with it.</param>
public sealed record DeleteObjectResult(int Room, string Fingerprint, int RemovedTriggers);

/// <summary>The answer of <c>objects.add-ghost-blocks</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Fingerprint">The fingerprint of the object list of the room after the change.</param>
/// <param name="Added">The number of ghost blocks that were added.</param>
public sealed record AddGhostBlocksResult(int Room, string Fingerprint, int Added);

/// <summary>The answer of <c>objects.generate-lua-names</c>.</summary>
/// <param name="Offered">The number of objects that support a Lua name and had none.</param>
public sealed record GenerateLuaNamesResult(int Offered);

/// <summary>The answer of <c>objects.color-static-meshes</c>.</summary>
/// <param name="Changed">The number of static meshes whose color changed.</param>
public sealed record ColorStaticMeshesResult(int Changed);

/// <summary>The answer of <c>objects.edit</c>.</summary>
/// <param name="Object">The object after the edit, as <c>objects.get</c> reads it.</param>
/// <param name="Changed">The names of the arguments whose value changed.</param>
public sealed record ObjectEditResult(
    [property: Description("The object after the edit, as objects.get reads it.")] ObjectDetailsResult Object,
    [property: Description("The names of the values that changed; empty when the object already had every value given, and then no undo step was made.")] IReadOnlyList<string> Changed);

/// <summary>The answer of <c>objects.duplicate</c>.</summary>
/// <param name="Copies">The copies, in the order of the placements.</param>
public sealed record DuplicateObjectResult(
    [property: Description("The copies, in the order of the placements: each with its address (room, index) and the fingerprint of the object list of its room after the copies were placed. Each copy gets a new script id of its own (TR4, TRNG) or a new Lua name of its own (Tomb Engine, and TRX moveables), as a stamped object does; the triggers of the original are not copied.")] IReadOnlyList<ObjectResult> Copies);

/// <summary>The answer of <c>objects.replace</c>.</summary>
/// <param name="Replaced">The number of objects that were replaced.</param>
/// <param name="Rooms">The number of rooms that held them.</param>
/// <param name="Objects">The first objects that were replaced, at most <see cref="MaxListedObjects"/>.</param>
/// <param name="More">The replaced objects that are not listed.</param>
public sealed record ReplaceObjectsResult(
    [property: Description("The number of objects that now show the new item.")] int Replaced,
    [property: Description("The number of rooms that held them.")] int Rooms,
    [property: Description("The first objects that were replaced, at most 50, in the order of the rooms, each with its address and the fingerprint of the object list of its room; their position, rotation, OCB, flags, tint, script id, Lua name and the triggers that point at them stay.")] IReadOnlyList<ObjectResult> Objects,
    [property: Description("The number of replaced objects that are not listed in objects; find them with objects.list.")] int More)
{
    /// <summary>The most replaced objects that the answer lists.</summary>
    public const int MaxListedObjects = 50;
}
