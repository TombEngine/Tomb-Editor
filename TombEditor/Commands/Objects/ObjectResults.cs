#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombEditor.Commands.Placeables;
using TombLib.LuaProperties;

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
/// <param name="Mesh">The name of the mesh of a static mesh, or <see langword="null"/>.</param>
/// <param name="Wad">The index of the wad that the object comes from when several wads are loaded, or <see langword="null"/>.</param>
/// <param name="Ocb">The OCB of a moveable or a static mesh, or <see langword="null"/>.</param>
/// <param name="Rotation">The rotation of an object that turns, or <see langword="null"/>.</param>
public sealed record ObjectSummary(
    [property: Description("The slot of the room of the object.")] int Room,
    [property: Description("The index of the object in the object list of the room, as objects.list gives it.")] int Index,
    [property: Description("The kind of the object: moveable, static, light, camera, flybyCamera, sink, soundSource, sprite, memo, importedGeometry, boxVolume, sphereVolume, portal, trigger or ghostBlock.")] string Kind,
    [property: Description("The words that the editor uses for the object.")] string Description,
    [property: Description("The position of the object in world units relative to the room, or null for a portal, a trigger or a ghost block.")] ObjectPosition? Position,
    [property: Description("The sectors of a portal, a trigger or a ghost block, or null for an object with a position.")] SectorArea? Area,
    [property: Description("The script id of the object, or null when it has none.")] uint? ScriptId,
    [property: Description("The Lua name of the object, or null when it has none.")] string? LuaName,
    [property: Description("Whether the object is missing: a moveable or a static mesh that the wads of the level lack, or an imported geometry without a model.")] bool Missing,
    [property: Description("The name of the mesh of a static mesh; left out when there is none.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Mesh = null,
    [property: Description("The index of the wad that the object comes from; left out with only one wad.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? Wad = null,
    [property: Description("The OCB of a moveable or a static mesh; left out for other objects.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    short? Ocb = null,
    [property: Description("The rotation of an object that turns; left out for other objects.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ObjectRotation? Rotation = null);

/// <summary>The answer of <c>objects.list</c>.</summary>
/// <param name="Room">The slot of the room, or <see langword="null"/> for the whole level.</param>
/// <param name="Fingerprint">The fingerprint of the object list of the room: a command that addresses an object by its index takes it and refuses when the list changed.</param>
/// <param name="Objects">The objects, in the order of their indexes: the objects with a position first, then portals, triggers and ghost blocks.</param>
/// <param name="Rooms">For the whole level, the fingerprints of the rooms of the listed objects.</param>
/// <param name="Remaining">For the whole level, the number of matching objects after the page.</param>
public sealed record ObjectListResult(
    [property: Description("The slot of the room, or null for the whole level.")] int? Room,
    [property: Description("The fingerprint of the object list of the room, which a command that names an object by its index takes; null for the whole level, where rooms has them.")] string? Fingerprint,
    [property: Description("The objects, by room and index: in a room the objects with a position first, then portals, triggers and ghost blocks.")] IReadOnlyList<ObjectSummary> Objects,
    [property: Description("For the whole level: the fingerprint of the object list of each room of the listed objects; left out for one room.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<RoomFingerprint>? Rooms = null,
    [property: Description("For the whole level: the number of matching objects after this page; left out for one room.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? Remaining = null);

/// <summary>The fingerprint of the object list of a room.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Fingerprint">The fingerprint.</param>
public sealed record RoomFingerprint(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The fingerprint of its object list, which the objects commands take with the room and an index.")] string Fingerprint);

/// <summary>The answer of a command that changed or added one object.</summary>
/// <param name="Object">The object after the change (its room and index may have changed).</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room after the change, so that the next command needs no new list.</param>
/// <param name="Hint">What there is to know about an object that was just added, or <see langword="null"/>.</param>
/// <param name="Notes">What to know about the result, or <see langword="null"/> (then left out of the answer).</param>
public sealed record ObjectResult(
    ObjectSummary Object,
    string Fingerprint,
    [property: Description("Only from objects.add: what the new object brings along and still needs, and whether Lara can stand on it; left out when there is nothing to say.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    PlacedObjectHint? Hint = null,
    [property: Description("What to know about the result, for example that objects.move put the object outside its room. Left out when there is nothing to know.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? Notes = null);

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
/// <param name="Notes">What the collision of the engine does not hold of the diagonal of a ghost block, or <see langword="null"/> (then left out of the answer) when it holds it.</param>
/// <param name="NewTriangles">The floors and ceilings of the collision that the run was allowed to make into triangles, or <see langword="null"/>.</param>
public sealed record ObjectEditResult(
    [property: Description("The object after the edit, as objects.get reads it.")] ObjectDetailsResult Object,
    [property: Description("The names of the values that changed; empty when the object already had every value given, and then no undo step was made.")] IReadOnlyList<string> Changed,
    [property: Description("What to know about the diagonal of a ghost block: what the collision of the engine does not hold of it, as in the notes of the sector commands (rules.get diagonalSteps), or that a drawn wall stands in its place. Left out when there is nothing to know.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? Notes = null,
    [property: Description(TriangleGuard.ListDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<TriangleSector>? NewTriangles = null);

/// <summary>The answer of <c>objects.duplicate</c>.</summary>
/// <param name="Copies">The copies, in the order of the placements.</param>
public sealed record DuplicateObjectResult(
    [property: Description("The copies, in the order of the placements: each with its address (room, index) and the fingerprint of the object list of its room after the copies were placed. Each copy gets a new script id of its own (TRNG) or a new Lua name of its own (Tomb Engine, and TRX moveables), as a stamped object does; the triggers of the original are not copied.")] IReadOnlyList<ObjectResult> Copies);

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

/// <summary>A Lua property of a moveable or a static mesh, as the item properties panel shows it.</summary>
/// <param name="Name">The internal name.</param>
/// <param name="DisplayName">The name that the panel shows.</param>
/// <param name="Type">The type of the value.</param>
/// <param name="Format">How the value is written as text.</param>
/// <param name="Value">The value of the object.</param>
/// <param name="Default">The default value.</param>
/// <param name="IsSet">Whether the object sets the property.</param>
/// <param name="Min">The smallest value of a number.</param>
/// <param name="Max">The largest value of a number.</param>
/// <param name="Entries">The entries of an enumeration.</param>
/// <param name="HasAlpha">Whether a color has an alpha.</param>
/// <param name="Category">The group of the property in the panel.</param>
/// <param name="Description">What the property does.</param>
/// <param name="OverriddenByOcb">Whether a nonzero OCB of the object overrides the property.</param>
public sealed record LuaPropertyEntry(
    [property: Description("The internal name of the property, which objects.set-lua-properties takes.")] string Name,
    [property: Description("The name that the item properties panel shows.")] string DisplayName,
    [property: Description("The type of the value: bool, int, float, string, vec2, vec3, rotation, color, time or enum.")] LuaPropertyType Type,
    [property: Description("How objects.set-lua-properties takes a value of this type as text.")] string Format,
    [property: Description("The value of the object as Lua text: what it sets, or else the default.")] string Value,
    [property: Description("The default value as Lua text: the value of the wad when it gives one, otherwise that of the property catalog.")] string Default,
    [property: Description("Whether the object sets a value of its own; false when it follows the default.")] bool IsSet,
    [property: Description("The smallest value of a number, or of each part of a vector; null when there is no limit or the type is not a number.")] double? Min,
    [property: Description("The largest value of a number, or of each part of a vector; null when there is no limit or the type is not a number.")] double? Max,
    [property: Description("The entries of an enumeration, numbered from 0; null for another type.")] IReadOnlyList<string>? Entries,
    [property: Description("For a color, whether it takes a fourth number for its alpha; null for another type.")] bool? HasAlpha,
    [property: Description("The group of the property in the panel, or null.")] string? Category,
    [property: Description("What the property does, from the property catalog.")] string Description,
    [property: Description("Whether a nonzero OCB of the object overrides the property, as the panel greys it out; set the OCB to 0 with objects.edit to use it.")] bool OverriddenByOcb);

/// <summary>What <c>objects.get-lua-properties</c> answers.</summary>
/// <param name="Object">The object with its address.</param>
/// <param name="Fingerprint">The fingerprint of the object list of the room.</param>
/// <param name="Properties">The properties.</param>
public sealed record LuaPropertiesResult(
    [property: Description("The object: its room, its index, its kind, its position, its script id and its Lua name.")] ObjectSummary Object,
    [property: Description("The fingerprint of the object list of the room, to pass with the room and the index to the objects commands.")] string Fingerprint,
    [property: Description("Every property that the property catalog defines for the slot of the object, in the order of the catalog, with its value; empty when the catalog defines none.")] IReadOnlyList<LuaPropertyEntry> Properties);

/// <summary>What <c>objects.set-lua-properties</c> answers.</summary>
/// <param name="Properties">The properties after the change.</param>
/// <param name="Changed">The names of the properties that changed.</param>
public sealed record SetLuaPropertiesResult(
    [property: Description("The object and its properties after the change, as objects.get-lua-properties reads them.")] LuaPropertiesResult Properties,
    [property: Description("The internal names of the properties whose value changed; empty when the object already had every value given, and then no undo step was made.")] IReadOnlyList<string> Changed);
