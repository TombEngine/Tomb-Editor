#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Commands.Seams;

/// <summary>What <c>seams.list</c> answers: the findings of the page, how many there are in all, and the rooms that have any.</summary>
/// <param name="Total">The number of findings of the rooms and the area that were checked.</param>
/// <param name="Offset">The number of findings skipped before the page.</param>
/// <param name="Remaining">The number of findings after the page.</param>
/// <param name="Rooms">The rooms with findings and how many each has, at most <see cref="SeamServices.MaxListedRooms"/>.</param>
/// <param name="RoomsLeft">The number of rooms with findings that <paramref name="Rooms"/> does not list.</param>
/// <param name="Findings">The findings of the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record SeamListResult(
    [property: Description("The number of T-junctions found in the checked rooms (and area), on every page.")] int Total,
    [property: Description("The number of findings skipped before this page.")] int Offset,
    [property: Description("The number of findings after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("The checked rooms that have findings, in the order of their slots, each with its count, at most 100.")] IReadOnlyList<SeamRoomCount> Rooms,
    [property: Description("The number of rooms with findings after the listed ones; 0 when rooms lists them all. Pass room to read the findings of one of them.")] int RoomsLeft,
    [property: Description("The findings of this page, by room, then sector (x, then z), face and corner.")] IReadOnlyList<SeamEntry> Findings,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>A room that has findings, with their number.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Name">The name of the room.</param>
/// <param name="Count">The number of findings of the room.</param>
public sealed record SeamRoomCount(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The name of the room.")] string Name,
    [property: Description("The number of T-junctions whose split edge belongs to the room.")] int Count);

/// <summary>A T-junction: corners of other faces inside a vertical edge of a face.</summary>
/// <param name="Room">The slot of the room of the face.</param>
/// <param name="X">The x of the sector of the face.</param>
/// <param name="Z">The z of the sector of the face.</param>
/// <param name="Face">The face whose edge is split.</param>
/// <param name="Corner">The corner of the sector that the edge stands on.</param>
/// <param name="Bottom">The lower end of the edge in units relative to the room.</param>
/// <param name="Top">The upper end of the edge in units relative to the room.</param>
/// <param name="Heights">The heights of the corners inside the edge in units relative to the room.</param>
/// <param name="AcrossPortal">Whether a face of another room meets the edge.</param>
/// <param name="Meeting">The faces whose corners lie inside the edge.</param>
/// <param name="Message">What is wrong.</param>
/// <param name="SuggestedFix">How to fix it.</param>
public sealed record SeamEntry(
    [property: Description("The slot of the room of the face.")] int Room,
    [property: Description("The x of the sector of the face, in the coordinates of the room.")] int X,
    [property: Description("The z of the sector of the face, in the coordinates of the room.")] int Z,
    [property: Description("The face whose vertical edge holds the junction, as sectors.get names faces, for example wall_PositiveX_QA (the floor step of the east side) or wall_NegativeZ_Middle.")] SectorFace Face,
    [property: Description("The corner of the sector that the edge stands on: xnZp, xpZp, xpZn or xnZn (n is the negative side, p the positive side of x and z). The arrow of geometry.raise that changes it is cornerNW for xnZp, cornerNE for xpZp, cornerSE for xpZn and cornerSW for xnZn (north is the positive side of z).")] SectorEdge Corner,
    [property: Description("The height of the lower end of the edge, in units relative to the room (256 per click).")] int Bottom,
    [property: Description("The height of the upper end of the edge, in units relative to the room.")] int Top,
    [property: Description("The heights where corners of other faces lie inside the edge, lowest first, in units relative to the room: the heights where the face needs a corner.")] IReadOnlyList<int> Heights,
    [property: Description("Whether a face of a room beyond a portal meets the edge.")] bool AcrossPortal,
    [property: Description("The faces whose corners lie inside the edge: the walls that end there, or the floors and ceilings when no wall does.")] IReadOnlyList<SeamMeetingFace> Meeting,
    [property: Description("What is wrong, with the heights in clicks.")] string Message,
    [property: Description("How to fix it, with the heights in clicks relative to the room: give the face a corner at the heights (a floor or ceiling subdivision, or a moved floor or ceiling of a wall, naming the corner arrow of geometry.raise), or match the heights of the neighbouring sectors so their corners meet the ends of the edge.")] string SuggestedFix);

/// <summary>A face that meets a split edge.</summary>
/// <param name="Room">The slot of the room of the face.</param>
/// <param name="X">The x of the sector of the face.</param>
/// <param name="Z">The z of the sector of the face.</param>
/// <param name="Face">The face.</param>
public sealed record SeamMeetingFace(
    [property: Description("The slot of the room of the face.")] int Room,
    [property: Description("The x of the sector of the face, in the coordinates of its room.")] int X,
    [property: Description("The z of the sector of the face, in the coordinates of its room.")] int Z,
    [property: Description("The face, as sectors.get names faces.")] SectorFace Face);
