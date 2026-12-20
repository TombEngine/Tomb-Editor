#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Commands.EnemyPathfinding;

/// <summary>The arguments of <c>pathfinding.summary</c>.</summary>
/// <param name="Kinds">The kinds of enemy to sum up, or <see langword="null"/> for every kind of the engine.</param>
/// <param name="Flipped">Whether to read the level with the flip maps on.</param>
public sealed record PathfindingSummaryArguments(
    [property: Description("The kinds of enemy to sum up: skeleton, basic, human and flyer in every engine, crocodile in the classic engines (TR1 to TR5), water and amphibious in TombEngine; without it every kind of the engine of the level.")] IReadOnlyList<EnemyZone>? Kinds = null,
    [property: Description("Whether to read the level with the flip maps on: the flip rooms stand in place of their base rooms, and the zones of that state count. Without it, false.")] bool Flipped = false);

/// <summary>The arguments of <c>pathfinding.map</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Kinds">The kinds of enemy to draw, or <see langword="null"/> for every kind of the engine.</param>
/// <param name="Area">The sectors to draw, or <see langword="null"/> for the whole room.</param>
/// <param name="Flipped">Whether to read the room with the flip maps on, or <see langword="null"/> to follow the room.</param>
public sealed record PathfindingMapArguments(
    [property: Description("The slot of the room in the level. A flip room is drawn with the flip maps on.")] int Room,
    [property: Description("The kinds of enemy to draw, one grid each: skeleton, basic, human and flyer in every engine, crocodile in the classic engines (TR1 to TR5), water and amphibious in TombEngine; without it every kind of the engine of the level.")] IReadOnlyList<EnemyZone>? Kinds = null,
    [property: Description("The sectors to draw, in the coordinates of the room, as rooms.map takes them; without it the whole room. A grid draws at most 32 by 32 sectors: a larger area is cut from its lowest corner, and the answer says so in cut.")] SectorRect? Area = null,
    [property: Description("Whether to read the room with the flip maps on: true draws the flip room of a base room in its place. Without it, false for a room and true for a flip room; false is refused for a flip room, whose sectors exist only with the flip maps on.")] bool? Flipped = null);

/// <summary>A sector of a room that an enemy is in or should reach.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
public sealed record PathfindingPlace(
    [property: Description("The slot of the room. With the flip maps on, a base room is read as its flip room. A flip room is refused unless flipped is true, because its sectors exist only with the flip maps on.")] int Room,
    [property: Description("The sector on X, in sectors from the corner of the room with the lowest X and Z (the border wall is 0).")] int X,
    [property: Description("The sector on Z, in sectors from the corner of the room with the lowest X and Z (the border wall is 0).")] int Z);

/// <summary>The arguments of <c>pathfinding.sector</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
/// <param name="Flipped">Whether to read the room with the flip maps on, or <see langword="null"/> to follow the room.</param>
public sealed record PathfindingSectorArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sector on X, in sectors from the corner of the room with the lowest X and Z (the border wall is 0).")] int X,
    [property: Description("The sector on Z, in sectors from the corner of the room with the lowest X and Z (the border wall is 0).")] int Z,
    [property: Description("Whether to read the room with the flip maps on: true reads the flip room of a base room in its place. Without it, false for a room and true for a flip room; false is refused for a flip room.")] bool? Flipped = null);

/// <summary>The arguments of <c>pathfinding.reach</c>.</summary>
/// <param name="Kind">The kind of enemy.</param>
/// <param name="From">The place of the enemy.</param>
/// <param name="To">The place to reach, or <see langword="null"/> for Lara.</param>
/// <param name="Flipped">Whether to read the level with the flip maps on.</param>
public sealed record PathfindingReachArguments(
    [property: Description("The kind of enemy: skeleton, basic, human and flyer in every engine, crocodile in the classic engines (TR1 to TR5), water and amphibious in TombEngine. pathfinding.summary says which enemies of the engine search each kind's zone; a kind whose zone no enemy of the engine searches (search noEnemy) is refused.")] EnemyZone Kind,
    [property: Description("The sector the enemy stands in.")] PathfindingPlace From,
    [property: Description("The sector it should reach; without it the sector Lara stands in (the first Lara of the level).")] PathfindingPlace? To = null,
    [property: Description("Whether to read the level with the flip maps on: the flip rooms stand in place of their base rooms. Without it, false. Pass true when from or to names a flip room; with false such a place is refused.")] bool Flipped = false);
