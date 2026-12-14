#nullable enable

using System.Collections.Generic;

namespace TombEditor.Commands.Objects;

/// <summary>A position in world units.</summary>
/// <param name="X">The x coordinate.</param>
/// <param name="Y">The y coordinate (up).</param>
/// <param name="Z">The z coordinate.</param>
public sealed record ObjectPosition(float X, float Y, float Z);

/// <summary>An area of sectors of a room, borders included.</summary>
/// <param name="X0">The first sector column.</param>
/// <param name="Z0">The first sector row.</param>
/// <param name="X1">The last sector column.</param>
/// <param name="Z1">The last sector row.</param>
public sealed record SectorArea(int X0, int Z0, int X1, int Z1);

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
public sealed record ObjectSummary(int Room, int Index, string Kind, string Description, ObjectPosition? Position, SectorArea? Area, uint? ScriptId, string? LuaName, bool Missing);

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
