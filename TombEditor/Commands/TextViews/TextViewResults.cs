#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;

namespace TombEditor.Commands.TextViews;

/// <summary>What <c>rooms.map</c> answers: the room, the area drawn, the grids with their legends, the portals and the objects of the area.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Name">The name of the room.</param>
/// <param name="SizeX">The number of sectors of the room on X.</param>
/// <param name="SizeZ">The number of sectors of the room on Z.</param>
/// <param name="Y">The y of the room in units.</param>
/// <param name="Type">The type of the room.</param>
/// <param name="Area">The sectors drawn.</param>
/// <param name="Cut">Why less than the asked area was drawn, or <see langword="null"/>.</param>
/// <param name="Reading">How to read the grids.</param>
/// <param name="Layers">The grids.</param>
/// <param name="Portals">The portals that touch the area.</param>
/// <param name="Objects">The objects that the objects grid shows, up to the cap.</param>
/// <param name="ObjectsLeft">The number of objects of the area that the list leaves out.</param>
/// <param name="ObjectListFingerprint">The fingerprint of the object list of the room.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record RoomMapResult(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The name of the room.")] string Name,
    [property: Description("The number of sectors of the room on x, the border walls included.")] int SizeX,
    [property: Description("The number of sectors of the room on z, the border walls included.")] int SizeZ,
    [property: Description("The y of the room in units (256 per click); the heights of the grids are relative to it.")] int Y,
    [property: Description("The type of the room: normal, rain, snow, water or quicksand.")] RoomType Type,
    [property: Description("The sectors that the grids show, in the coordinates of the room.")] SectorRect Area,
    [property: Description("Why the map shows less than the asked area, with the way to see the rest; null when it shows all of it.")] string? Cut,
    [property: Description("How to read the grids: the orientation, the labels and the units.")] string Reading,
    [property: Description("The grids that were asked for, in the order plan, floor, ceiling, objects, flags, each with its rows and its legend.")] IReadOnlyList<TextLayer> Layers,
    [property: Description("The portals that cover a sector of the area, by letter: the room each leads to (its slot), its side and its sectors.")] IReadOnlyList<MapPortal> Portals,
    [property: Description("The objects that the objects grid shows, in the order of the object list of the room, at most 100.")] IReadOnlyList<MapObjectEntry> Objects,
    [property: Description("The number of objects of the area that the list leaves out after the first 100; ask for a smaller area or fewer object kinds to list them.")] int ObjectsLeft,
    [property: Description("The fingerprint of the object list of the room, which the objects commands take with an index as the address of an object.")] string ObjectListFingerprint,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>An object of a map, with its symbol, its sector and its address.</summary>
/// <param name="Symbol">The symbol of the object in the objects grid.</param>
/// <param name="Index">The index of the object in the object list of the room.</param>
/// <param name="Kind">The kind of the object, as <c>objects.list</c> names it.</param>
/// <param name="Name">The name of the object.</param>
/// <param name="X">The column of the sector of the object.</param>
/// <param name="Z">The row of the sector of the object.</param>
public sealed record MapObjectEntry(
    [property: Description("The symbol of the object in the objects grid (a count replaces it where several objects share a sector).")] string Symbol,
    [property: Description("The index of the object in the object list of the room; with the room and objectListFingerprint it is the address that objects.get and the objects commands take.")] int Index,
    [property: Description("The kind of the object, as objects.list names it.")] string Kind,
    [property: Description("The name of the object as the editor shows it.")] string Name,
    [property: Description("The x of the sector that the object stands in.")] int X,
    [property: Description("The z of the sector that the object stands in.")] int Z);

/// <summary>What <c>rooms.section</c> answers: the cut, the grid with its legend and the portals of the cut.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Axis">The axis of the cut.</param>
/// <param name="At">The row or column of the cut.</param>
/// <param name="From">The first sector drawn along the cut.</param>
/// <param name="To">The last sector drawn along the cut.</param>
/// <param name="Cut">Why less than the asked range was drawn, or <see langword="null"/>.</param>
/// <param name="Reading">How to read the grid.</param>
/// <param name="Bottom">The bottom of the lowest row in clicks.</param>
/// <param name="Top">The top of the highest row in clicks.</param>
/// <param name="ClicksPerRow">The clicks that one row spans.</param>
/// <param name="Section">The grid.</param>
/// <param name="Portals">The portals of the cut.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record RoomSectionResult(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The axis along which the cut runs: x or z.")] SectionAxis Axis,
    [property: Description("The z of the row (axis x) or the x of the column (axis z) that the cut runs through.")] int At,
    [property: Description("The first sector along the cut that the grid shows.")] int From,
    [property: Description("The last sector along the cut that the grid shows.")] int To,
    [property: Description("Why the section shows less than the asked range, with the way to see the rest; null when it shows all of it.")] string? Cut,
    [property: Description("How to read the grid: where the cut runs, the side it is seen from, and the height of a row.")] string Reading,
    [property: Description("The height of the bottom of the lowest row, in clicks relative to the y of the room: one click below the lowest floor of the cut.")] int Bottom,
    [property: Description("The height of the top of the highest row, in clicks relative to the y of the room: at least one click above the highest ceiling of the cut.")] int Top,
    [property: Description("The clicks that one row spans: 1, or more for a room taller than 64 clicks.")] int ClicksPerRow,
    [property: Description("The grid of the section, top row first, with its legend.")] TextLayer Section,
    [property: Description("The portals that cover a sector of the cut, by letter: the room each leads to (its slot), its side and its sectors.")] IReadOnlyList<MapPortal> Portals,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
