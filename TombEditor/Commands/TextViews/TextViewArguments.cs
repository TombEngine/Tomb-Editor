#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.TextViews;

namespace TombEditor.Commands.TextViews;

/// <summary>The arguments of <c>rooms.map</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors to draw, or <see langword="null"/> for the whole room.</param>
/// <param name="Layers">The grids to draw, or <see langword="null"/> for all of them.</param>
/// <param name="ObjectKinds">The kinds of objects to show and list, or <see langword="null"/> for every kind.</param>
public sealed record RoomMapArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to draw, in the coordinates of the room; without it the whole room. A map draws at most 32 by 32 sectors: a larger area is cut from its lowest corner, and the answer says so in cut.")] SectorRect? Area = null,
    [property: Description("The grids to draw: plan (walls, diagonal walls, floor and the openings of the portals), floor and ceiling (heights and slopes in clicks), objects and flags (triggers and sector flags); without it all five.")] IReadOnlyList<RoomMapLayer>? Layers = null,
    [property: Description("The kinds of objects that the objects grid shows and the answer lists: lara, moveable, static, light, camera, flybyCamera, sink, soundSource, sprite, volume, importedGeometry and memo; without it every kind.")] IReadOnlyList<MapObjectKind>? ObjectKinds = null);

/// <summary>The arguments of <c>rooms.section</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Axis">The axis along which the cut runs.</param>
/// <param name="At">The row or column that the cut runs through.</param>
/// <param name="From">The first sector along the cut, or <see langword="null"/> for the first of the room.</param>
/// <param name="To">The last sector along the cut, or <see langword="null"/> for the last of the room.</param>
public sealed record RoomSectionArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The axis along which the cut runs: x cuts through one row of sectors (one z) and is seen from the south, z cuts through one column (one x) and is seen from the east.")] SectionAxis Axis,
    [property: Description("The z of the row (for axis x) or the x of the column (for axis z) that the cut runs through, in sectors of the room.")] int At,
    [property: Description("The first sector along the cut to draw (an x for axis x, a z for axis z); without it the first sector of the room.")] int? From = null,
    [property: Description("The last sector along the cut to draw; without it the last sector of the room. A section draws at most 64 sectors: a longer range is cut, and the answer says so in cut.")] int? To = null);
