#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace TombEditor.Commands.Blueprints;

/// <summary>The arguments of <c>rooms.build</c>.</summary>
/// <param name="Blueprint">The text of the grids.</param>
/// <param name="Room">The slot of the room to reshape, or <see langword="null"/> to build a new room.</param>
/// <param name="X">The x of a new room in world sectors.</param>
/// <param name="Y">The y of a new room in units.</param>
/// <param name="Z">The z of a new room in world sectors.</param>
/// <param name="Name">The name of a new room.</param>
/// <param name="Slot">The slot of a new room.</param>
/// <param name="PortalRooms">The rooms that new portals lead to, where more than one room could be connected.</param>
/// <param name="VisualOffset">Whether a height that is not whole clicks is wanted for its looks in an engine that collides at whole clicks.</param>
/// <param name="AllowTriangles">Whether this run may make floors and ceilings that are not square in a level that is without them.</param>
public sealed record BuildRoomArguments(
    [property: Description("The blueprint: the plan, floor and ceiling grids of rooms.map as text, one or more of them. Each grid starts with a line that names it (plan, floor or ceiling), then its rows as rooms.map answers them: the row z\\x with the x of each column, then one row per z from the highest down, each starting with its z. Cells are separated by spaces. Example: \"plan\\nz\\\\x 0 1 2 3\\n2 # # # #\\n1 # . . #\\n0 # # # #\\nfloor\\nz\\\\x 0 1 2 3\\n2 # # # #\\n1 # 0 0>2 #\\n0 # # # #\".")] string Blueprint,
    [property: Description("The slot of the room to reshape; without it a new room is built from the blueprint. The labels of the blueprint are the sectors of this room: a blueprint inside the room reshapes those sectors, and one that covers the whole room and reaches beyond it grows the room to its size.")] int? Room = null,
    [property: Description("Only for a new room: the x of its first column (x 0 of the blueprint) in world sectors, as rooms.list gives the x of a room; 0 without it.")] int? X = null,
    [property: Description("Only for a new room: the y of the room in units (256 per click); the heights of the blueprint are clicks above or below it. 0 without it.")] int? Y = null,
    [property: Description("Only for a new room: the z of its first row (z 0 of the blueprint) in world sectors; 0 without it.")] int? Z = null,
    [property: Description("Only for a new room: its name; without it Room and the slot.")] string? Name = null,
    [property: Description("Only for a new room: the free slot to put it in; without it the first free slot.")] int? Slot = null,
    [property: Description("The room that a new portal leads to, by the letter that marks the portal in the blueprint; needed only when more than one room could be connected there, and the refusal then names them.")] IReadOnlyList<BlueprintPortalRoom>? PortalRooms = null,
    [property: Description(WholeClicks.OffsetDescription)] bool VisualOffset = false,
    [property: Description(TriangleGuard.AllowDescription)] bool AllowTriangles = false);

/// <summary>The room that a new portal of a blueprint leads to.</summary>
/// <param name="Letter">The letter that marks the portal in the blueprint.</param>
/// <param name="Room">The slot of the room.</param>
public sealed record BlueprintPortalRoom(
    [property: Description("The letter that marks the new portal in the blueprint.")] string Letter,
    [property: Description("The slot of the room that the portal leads to.")] int Room);
