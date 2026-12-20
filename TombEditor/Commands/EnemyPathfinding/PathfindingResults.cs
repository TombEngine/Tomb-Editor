#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Commands.EnemyPathfinding;

/// <summary>What <c>pathfinding.summary</c> answers: the size of the pathfinding data and the zones of each kind of enemy.</summary>
/// <param name="GameVersion">The game version the data was built for.</param>
/// <param name="Flipped">Whether the level was read with the flip maps on.</param>
/// <param name="Boxes">The number of boxes.</param>
/// <param name="Overlaps">The number of overlaps.</param>
/// <param name="BoxLimitReached">Whether the boxes reached the limit of the engine.</param>
/// <param name="OverlapLimitReached">Whether the overlaps reached the limit of the engine.</param>
/// <param name="Warnings">The warnings of the generator.</param>
/// <param name="WarningsLeft">The number of warnings that <paramref name="Warnings"/> leaves out.</param>
/// <param name="Lara">The sector of Lara, or <see langword="null"/>.</param>
/// <param name="Kinds">The zones of each kind of enemy.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record PathfindingSummaryResult(
    [property: Description("The game version the data was built for; it decides the kinds of enemy and the rules of their zones.")] TRVersion.Game GameVersion,
    [property: Description("Whether the level was read with the flip maps on.")] bool Flipped,
    [property: Description("The number of boxes: rectangles of sectors with one floor height that enemies walk on.")] int Boxes,
    [property: Description("The number of overlaps: the links from one box to the boxes an enemy can step to.")] int Overlaps,
    [property: Description("Whether the boxes reached the box limit of the engine; the generator then stops and builds no overlaps, so no enemy moves. Reduce the level or split it.")] bool BoxLimitReached,
    [property: Description("Whether the overlaps reached the overlap limit of the engine; the generator then stops adding them.")] bool OverlapLimitReached,
    [property: Description("The warnings of the generator, such as portals it cannot follow; at most 20.")] IReadOnlyList<string> Warnings,
    [property: Description("The number of warnings after the listed ones.")] int WarningsLeft,
    [property: Description("The sector Lara stands in (the first Lara of the level), or null when none is placed.")] PathfindingPlaceInfo? Lara,
    [property: Description("For each kind of enemy that was asked for: what its zones mean and the largest of them.")] IReadOnlyList<PathfindingKindSummary> Kinds,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>The zones of one kind of enemy across the level.</summary>
/// <param name="Kind">The kind of enemy.</param>
/// <param name="Search">How the engine searches the boxes for this kind.</param>
/// <param name="Rule">The rule the generator builds the zones with.</param>
/// <param name="Engine">How the engine uses the zones.</param>
/// <param name="ZoneCount">The number of zones.</param>
/// <param name="LaraZone">The zone of Lara's sector, or <see langword="null"/>.</param>
/// <param name="Zones">The largest zones.</param>
/// <param name="ZonesLeft">The number of zones that <paramref name="Zones"/> leaves out.</param>
public sealed record PathfindingKindSummary(
    [property: Description("The kind of enemy.")] EnemyZone Kind,
    [property: Description("How the engine searches the boxes for this kind: zone (only the boxes of the zone of the enemy), everyBox (the engine ignores the zone and searches every box over the overlaps that are not jumps, so the zones do not limit such an enemy) or noEnemy (no enemy of the engine searches this zone; it says nothing about where an enemy goes).")] EnemySearch Search,
    [property: Description("The rule the generator joins two boxes into one zone of this kind with, heights in world units (256 per click).")] string Rule,
    [property: Description("Which enemies the engine gives this zone and what its search checks on top of the zone (their own step up and drop, jumps, monkey swings), from the engine sources.")] string Engine,
    [property: Description("The number of zones of this kind: groups of boxes that such an enemy can reach from each other where search is zone.")] int ZoneCount,
    [property: Description("The zone of the box of Lara's sector, or null when no Lara is placed or her sector is in no box.")] int? LaraZone,
    [property: Description("The zones with the most sectors, largest first, at most 10; Lara's zone is always listed.")] IReadOnlyList<PathfindingZoneInfo> Zones,
    [property: Description("The number of zones after the listed ones.")] int ZonesLeft);

/// <summary>A zone of one kind of enemy across the level.</summary>
/// <param name="Zone">The zone number.</param>
/// <param name="Boxes">The number of boxes of the zone.</param>
/// <param name="Sectors">The number of sectors of the zone.</param>
/// <param name="Rooms">The slots of the rooms with sectors of the zone.</param>
/// <param name="RoomsLeft">The number of rooms that <paramref name="Rooms"/> leaves out.</param>
/// <param name="Lara">Whether Lara's sector is in the zone.</param>
public sealed record PathfindingZoneInfo(
    [property: Description("The zone number, from 1; it is the same for every box of the zone.")] int Zone,
    [property: Description("The number of boxes of the zone.")] int Boxes,
    [property: Description("The number of sectors whose box is in the zone, in every room.")] int Sectors,
    [property: Description("The slots of the rooms that have sectors of the zone, at most 20, in the order the engine numbers the rooms.")] IReadOnlyList<int> Rooms,
    [property: Description("The number of rooms after the listed ones.")] int RoomsLeft,
    [property: Description("Whether Lara's sector is in the zone.")] bool Lara);

/// <summary>A sector, with the room it was read in.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
public sealed record PathfindingPlaceInfo(
    [property: Description("The slot of the room; with the flip maps on, the flip room that stands in place of a base room.")] int Room,
    [property: Description("The sector on X, in the room.")] int X,
    [property: Description("The sector on Z, in the room.")] int Z);

/// <summary>What <c>pathfinding.map</c> answers: the plan of the room and one grid of zones per kind of enemy.</summary>
/// <param name="Room">The slot of the room asked for.</param>
/// <param name="ReadRoom">The slot of the room whose sectors were drawn.</param>
/// <param name="Name">The name of that room.</param>
/// <param name="Flipped">Whether the room was read with the flip maps on.</param>
/// <param name="Area">The sectors drawn.</param>
/// <param name="Cut">Why less than the asked area was drawn, or <see langword="null"/>.</param>
/// <param name="Reading">How to read the grids.</param>
/// <param name="Plan">The plan grid of the text map.</param>
/// <param name="Layers">The grids of zones.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record PathfindingMapResult(
    [property: Description("The slot of the room asked for.")] int Room,
    [property: Description("The slot of the room whose sectors were drawn: the flip room of the room when it was read with the flip maps on.")] int ReadRoom,
    [property: Description("The name of the room that was drawn.")] string Name,
    [property: Description("Whether the room was read with the flip maps on.")] bool Flipped,
    [property: Description("The sectors that the grids show, in the coordinates of the room.")] SectorRect Area,
    [property: Description("Why the grids show less than the asked area, with the way to see the rest; null when they show all of it.")] string? Cut,
    [property: Description("How to read the grids: the orientation, the labels and the units.")] string Reading,
    [property: Description("The plan grid of rooms.map over the same area (walls, diagonal walls, floor and portal letters), to read the grids of zones against.")] TextLayer Plan,
    [property: Description("One grid of zones for each kind of enemy that was asked for, in the order of the kinds of the engine.")] IReadOnlyList<PathfindingMapLayer> Layers,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>The grid of zones of one kind of enemy in a room.</summary>
/// <param name="Kind">The kind of enemy.</param>
/// <param name="Search">How the engine searches the boxes for this kind.</param>
/// <param name="Grid">The grid and its legend.</param>
/// <param name="Zones">The zones of the grid.</param>
/// <param name="ZonesLeft">The number of zones that <paramref name="Zones"/> leaves out.</param>
public sealed record PathfindingMapLayer(
    [property: Description("The kind of enemy.")] EnemyZone Kind,
    [property: Description("How the engine searches the boxes for this kind: zone (only the boxes of the zone of the enemy), everyBox (the engine ignores the zone and searches every box over the overlaps that are not jumps, so the zones do not limit such an enemy) or noEnemy (no enemy of the engine searches this zone; it says nothing about where an enemy goes).")] EnemySearch Search,
    [property: Description("The grid, named after the kind (for example basicZones): # wall, : wall portal (its sectors are boxes of the room beyond), - a floor in no box where no enemy stands, and a letter for each zone, A for the lowest zone number in the grid; where search is zone, sectors with the same letter are reachable from each other by such an enemy and sectors with different letters are not. ? marks the zones after the 52nd letter.")] TextLayer Grid,
    [property: Description("The zones that the grid shows, in the order of their letters, at most 52.")] IReadOnlyList<PathfindingMapZone> Zones,
    [property: Description("The number of zones of the grid after the listed ones (drawn as ?).")] int ZonesLeft);

/// <summary>A zone that a grid of zones shows.</summary>
/// <param name="Symbol">The letter of the zone.</param>
/// <param name="Zone">The zone number.</param>
/// <param name="Sectors">Rectangles that cover the sectors of the zone in the grid.</param>
/// <param name="SectorCount">The number of sectors of the zone in the grid.</param>
/// <param name="LowestFloor">The lowest floor of its boxes.</param>
/// <param name="HighestFloor">The highest floor of its boxes.</param>
/// <param name="Slope">Whether one of its boxes is a slope.</param>
/// <param name="Water">Whether one of its boxes is under water.</param>
/// <param name="Lara">Whether it is Lara's zone.</param>
/// <param name="LevelSectors">The number of sectors of the zone in the level.</param>
/// <param name="LevelRooms">The slots of the rooms of the zone.</param>
/// <param name="LevelRoomsLeft">The number of rooms that <paramref name="LevelRooms"/> leaves out.</param>
public sealed record PathfindingMapZone(
    [property: Description("The letter of the zone in the grid.")] string Symbol,
    [property: Description("The zone number, as pathfinding.summary and pathfinding.reach give it.")] int Zone,
    [property: Description("Rectangles of sectors, in the coordinates of the room, that together cover exactly the sectors of the zone in the grid.")] IReadOnlyList<SectorRect> Sectors,
    [property: Description("The number of sectors of the zone in the grid.")] int SectorCount,
    [property: Description("The lowest floor of the boxes of these sectors, in world units (Y up, 256 per click); a box below a floor portal has the floor of the room below.")] int LowestFloor,
    [property: Description("The highest floor of the boxes of these sectors, in world units (Y up).")] int HighestFloor,
    [property: Description("Whether one of the boxes is a slope, which the enemies that walk do not enter.")] bool Slope,
    [property: Description("Whether one of the boxes is under water.")] bool Water,
    [property: Description("Whether Lara's sector is in the zone.")] bool Lara,
    [property: Description("The number of sectors of the zone in the whole level.")] int LevelSectors,
    [property: Description("The slots of the rooms that have sectors of the zone, at most 20, in the order the engine numbers the rooms.")] IReadOnlyList<int> LevelRooms,
    [property: Description("The number of rooms of the zone after the listed ones.")] int LevelRoomsLeft);

/// <summary>What <c>pathfinding.sector</c> answers: the box of a sector, its zones and the boxes it leads to.</summary>
/// <param name="Room">The slot of the room asked for.</param>
/// <param name="ReadRoom">The slot of the room that was read.</param>
/// <param name="X">The sector on X.</param>
/// <param name="Z">The sector on Z.</param>
/// <param name="Flipped">Whether the room was read with the flip maps on.</param>
/// <param name="Box">The box of the sector, or <see langword="null"/>.</param>
/// <param name="Zones">The zone of the box for each kind of enemy.</param>
/// <param name="Overlaps">The boxes the box leads to.</param>
/// <param name="OverlapsLeft">The number of overlaps that <paramref name="Overlaps"/> leaves out.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record PathfindingSectorResult(
    [property: Description("The slot of the room asked for.")] int Room,
    [property: Description("The slot of the room that was read: the flip room of the room with the flip maps on.")] int ReadRoom,
    [property: Description("The sector on X, in the room.")] int X,
    [property: Description("The sector on Z, in the room.")] int Z,
    [property: Description("Whether the room was read with the flip maps on.")] bool Flipped,
    [property: Description("The box of the sector, or null when the sector is in no box and no enemy stands there (a wall, a border sector, a floor not walkable for enemies, a room without pathfinding, a dry floor too steep for the engine).")] PathfindingBoxInfo? Box,
    [property: Description("The zone of the box for each kind of enemy of the engine; empty when the sector is in no box.")] IReadOnlyList<PathfindingKindZone> Zones,
    [property: Description("The boxes an enemy can step to from this box that exist in this flip state, in the order the data lists them, at most 50.")] IReadOnlyList<PathfindingOverlapInfo> Overlaps,
    [property: Description("The number of overlaps after the listed ones.")] int OverlapsLeft,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>A box of the pathfinding data.</summary>
/// <param name="Index">The index of the box.</param>
/// <param name="Room">The slot of the room of the box.</param>
/// <param name="Sectors">The sectors of the box in the coordinates of that room.</param>
/// <param name="Floor">The floor of the box.</param>
/// <param name="Slope">Whether the box is a slope.</param>
/// <param name="Water">Whether the box is under water.</param>
/// <param name="Shallow">Whether the box is in shallow water.</param>
/// <param name="Monkey">Whether the box has a monkey swing.</param>
/// <param name="Blockable">Whether the box can be blocked.</param>
public sealed record PathfindingBoxInfo(
    [property: Description("The index of the box in the level, as the compiler numbers the boxes.")] int Index,
    [property: Description("The slot of the room the box was found in: the room of the floor below a floor portal.")] int Room,
    [property: Description("The sectors of the box, in the coordinates of that room; a box can run on through a wall portal past the edge of the room.")] SectorRect Sectors,
    [property: Description("The floor of the box in world units (Y up, 256 per click): the average of the corners of the sector it grew from.")] int Floor,
    [property: Description("Whether the box is a slope: a dry floor too steep to walk on, which the enemies that walk do not enter (TR1, TR2 and TombEngine).")] bool Slope,
    [property: Description("Whether the box is under water.")] bool Water,
    [property: Description("Whether the box is in water shallow enough to wade (TombEngine only).")] bool Shallow,
    [property: Description("Whether the sectors of the box have a monkey swing (TR3 and later).")] bool Monkey,
    [property: Description("Whether the box is the one sector of a sector with the box flag, which doors and other objects can block.")] bool Blockable);

/// <summary>The zone of a box for one kind of enemy.</summary>
/// <param name="Kind">The kind of enemy.</param>
/// <param name="Zone">The zone number.</param>
public sealed record PathfindingKindZone(
    [property: Description("The kind of enemy.")] EnemyZone Kind,
    [property: Description("The zone of the box for this kind; boxes with the same zone are reachable from each other by such an enemy.")] int Zone);

/// <summary>An overlap from a box to another box.</summary>
/// <param name="Box">The box it leads to.</param>
/// <param name="Rise">The change of floor.</param>
/// <param name="Jump">Whether it is a jump.</param>
/// <param name="Monkey">Whether it counts as a monkey swing.</param>
/// <param name="SameZone">The kinds of enemy for which the box it leads to is in the same zone.</param>
public sealed record PathfindingOverlapInfo(
    [property: Description("The box the overlap leads to.")] PathfindingBoxInfo Box,
    [property: Description("Its floor less the floor of the box of the sector, in world units: positive up, negative down.")] int Rise,
    [property: Description("Whether the overlap is a jump over a gap of one or two sectors (TR4 and later).")] bool Jump,
    [property: Description("Whether the overlap counts as a monkey swing.")] bool Monkey,
    [property: Description("The kinds of enemy whose zone joins the two boxes.")] IReadOnlyList<EnemyZone> SameZone);

/// <summary>What <c>pathfinding.reach</c> answers: whether the enemy reaches the place, and the path of boxes when it does.</summary>
/// <param name="Kind">The kind of enemy.</param>
/// <param name="Flipped">Whether the level was read with the flip maps on.</param>
/// <param name="Search">How the engine searches the boxes for the kind.</param>
/// <param name="Reachable">Whether the enemy can reach the place.</param>
/// <param name="Outcome">What was found.</param>
/// <param name="Message">What was found, in words.</param>
/// <param name="From">The place of the enemy.</param>
/// <param name="To">The place to reach.</param>
/// <param name="ToIsLara">Whether the place to reach is Lara's.</param>
/// <param name="Path">The boxes of the path.</param>
/// <param name="PathLeft">The number of boxes that <paramref name="Path"/> leaves out.</param>
/// <param name="PathKeepsToZoneRule">Whether every step of the path passes the rule of the zone, or <see langword="null"/> when the engine ignores the zone.</param>
/// <param name="MaxRise">The highest step up.</param>
/// <param name="MaxDrop">The deepest step down.</param>
/// <param name="Jumps">The number of jumps.</param>
/// <param name="MonkeySwings">The number of monkey swings.</param>
/// <param name="Rule">The rule of the zone.</param>
/// <param name="Engine">How the engine uses the zone.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record PathfindingReachResult(
    [property: Description("The kind of enemy.")] EnemyZone Kind,
    [property: Description("Whether the level was read with the flip maps on.")] bool Flipped,
    [property: Description("How the engine searches the boxes for this kind, which decides the answer: zone (the two sectors must be in one zone of the kind) or everyBox (the engine ignores the zone, and a chain of overlaps without jumps must join the boxes of the two sectors). A kind whose zone no enemy searches is refused.")] EnemySearch Search,
    [property: Description("Whether such an enemy can get from one sector to the other as far as the pathfinding data goes, searched as the engine searches for the kind (see search). The engine still checks each step against the enemy's own step up and drop (see engine, maxRise and maxDrop).")] bool Reachable,
    [property: Description("What was found: reachable, startInNoBox (no enemy stands at from), goalInNoBox (no enemy stands at to), otherZone (the sectors are in different zones; search zone) or notConnected (no chain of overlaps without jumps joins the boxes; search everyBox).")] EnemyReachOutcome Outcome,
    [property: Description("What was found, in words, with what to change when the enemy cannot get there.")] string Message,
    [property: Description("The place of the enemy, with its box and zone.")] PathfindingReachEnd From,
    [property: Description("The place to reach, with its box and zone.")] PathfindingReachEnd To,
    [property: Description("Whether the place to reach is the sector Lara stands in.")] bool ToIsLara,
    [property: Description("When reachable, a shortest chain of boxes that the search takes (the boxes of the zone, or every box for search everyBox) from the box of the enemy to the box of the goal, both included, at most 200; empty otherwise.")] IReadOnlyList<PathfindingPathStep> Path,
    [property: Description("The number of boxes of the path after the listed ones.")] int PathLeft,
    [property: Description("Whether every step of the path passes the rule the zone was built with (see rule); when false, the zone joins the boxes but this path only keeps to the boxes of the zone. Null for search everyBox, where the zone does not apply.")] bool? PathKeepsToZoneRule,
    [property: Description("The highest step up of the path, in world units (256 per click).")] int MaxRise,
    [property: Description("The deepest step down of the path, in world units, as a positive number.")] int MaxDrop,
    [property: Description("The number of jumps over a gap that the path takes.")] int Jumps,
    [property: Description("The number of steps of the path that count as monkey swings.")] int MonkeySwings,
    [property: Description("The rule the generator joins two boxes into one zone of this kind with.")] string Rule,
    [property: Description("Which enemies the engine gives this zone and what its search checks on top of the zone, from the engine sources.")] string Engine,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>A place of <c>pathfinding.reach</c>, with its box and zone.</summary>
/// <param name="Room">The slot of the room that was read.</param>
/// <param name="X">The sector on X.</param>
/// <param name="Z">The sector on Z.</param>
/// <param name="Box">The index of the box, or <see langword="null"/>.</param>
/// <param name="Zone">The zone of the box, or <see langword="null"/>.</param>
/// <param name="Floor">The floor of the box, or <see langword="null"/>.</param>
public sealed record PathfindingReachEnd(
    [property: Description("The slot of the room that was read: the flip room of a base room with the flip maps on.")] int Room,
    [property: Description("The sector on X, in the room.")] int X,
    [property: Description("The sector on Z, in the room.")] int Z,
    [property: Description("The index of the box of the sector, or null when the sector is in no box.")] int? Box,
    [property: Description("The zone of the box for the kind of enemy, or null when the sector is in no box. For search everyBox the engine does not read it.")] int? Zone,
    [property: Description("The floor of the box in world units (Y up), or null when the sector is in no box.")] int? Floor);

/// <summary>A box of a path.</summary>
/// <param name="Box">The index of the box.</param>
/// <param name="Room">The slot of the room of the box.</param>
/// <param name="Sectors">The sectors of the box in the coordinates of that room.</param>
/// <param name="Floor">The floor of the box.</param>
/// <param name="Rise">The change of floor from the box before.</param>
/// <param name="Jump">Whether the step into the box is a jump.</param>
/// <param name="Monkey">Whether the step into the box counts as a monkey swing.</param>
public sealed record PathfindingPathStep(
    [property: Description("The index of the box.")] int Box,
    [property: Description("The slot of the room the box was found in.")] int Room,
    [property: Description("The sectors of the box, in the coordinates of that room.")] SectorRect Sectors,
    [property: Description("The floor of the box in world units (Y up, 256 per click).")] int Floor,
    [property: Description("Its floor less the floor of the box before, in world units: positive up, negative down; 0 for the first box.")] int Rise,
    [property: Description("Whether the step into the box is a jump over a gap.")] bool Jump,
    [property: Description("Whether the step into the box counts as a monkey swing.")] bool Monkey);
