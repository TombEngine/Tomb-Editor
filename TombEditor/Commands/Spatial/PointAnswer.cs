#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Spatial;

/// <summary>A sector of a room with its own floor and ceiling at a point.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
/// <param name="Floor">The world height of the floor of the room at the point.</param>
/// <param name="Ceiling">The world height of the ceiling of the room at the point.</param>
/// <param name="Water">Whether the room is a water room.</param>
public sealed record RoomPoint(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector on X, in the room.")] int X,
    [property: Description("The sector on Z, in the room.")] int Z,
    [property: Description("The world height of the floor of this room at the point, in world units (Y up); a floor portal counts as the floor of the room.")] int Floor,
    [property: Description("The world height of the ceiling of this room at the point, in world units; a ceiling portal counts as the ceiling of the room.")] int Ceiling,
    [property: Description("Whether the room is a water room.")] bool Water);

/// <summary>A solid floor or ceiling, with the sector that holds it.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
/// <param name="Height">The world height.</param>
public sealed record SurfaceAt(
    [property: Description("The slot of the room whose floor or ceiling it is.")] int Room,
    [property: Description("The sector on X, in that room.")] int X,
    [property: Description("The sector on Z, in that room.")] int Z,
    [property: Description("The world height of the surface at the point, in world units (Y up, 256 per click).")] int Height);

/// <summary>The answer of <c>space.at</c>.</summary>
/// <param name="Place">Where the point is.</param>
/// <param name="WorldX">The world sector of the point on X.</param>
/// <param name="WorldZ">The world sector of the point on Z.</param>
/// <param name="Sector">The sector that holds the point, or the nearest one.</param>
/// <param name="HeightAboveFloor">The height of the point above the solid floor under it.</param>
/// <param name="Floor">The solid floor under the point.</param>
/// <param name="Ceiling">The solid ceiling over the point.</param>
/// <param name="Column">Every room over the point.</param>
/// <param name="Fingerprint">The fingerprint of the values of the answer.</param>
public sealed record PointAnswer(
    [property: Description("Where the point is: open (in the open space of a room), inWall (in a wall or the wall half of a diagonal wall), belowFloor or aboveCeiling (of the nearest room), or outsideRooms (over no room). Flip rooms are left out: the level is read with every flip map off.")] PointPlace Place,
    [property: Description("The world sector of the point on X: the world X divided by 1024, rounded down.")] int WorldX,
    [property: Description("The world sector of the point on Z: the world Z divided by 1024, rounded down.")] int WorldZ,
    [property: Description("The room and sector whose open space holds the point, with its own floor and ceiling at the point; when no room holds it, the nearest one; null over no room.")] RoomPoint? Sector,
    [property: Description("The height of the point above the solid floor under it, in world units; null when the point is not in open space.")] int? HeightAboveFloor,
    [property: Description("The solid floor under the point, through open floor portals into the rooms below; null when the point is not in open space.")] SurfaceAt? Floor,
    [property: Description("The solid ceiling over the point, through open ceiling portals into the rooms above; null when the point is not in open space.")] SurfaceAt? Ceiling,
    [property: Description("Every room that has an open sector over the point, from the lowest floor up, with its own floor and ceiling there: rooms stacked by portals or overlapping.")] IReadOnlyList<RoomPoint> Column,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
