#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Seams;

/// <summary>
/// A T-junction of the room geometry: corners of other faces lie inside a vertical edge of a face instead of on one of its corners. The face draws its edge in one piece
/// while the faces beside it change at those corners, so with vertex lighting the light jumps along the edge, and the edge can show a crack.
/// </summary>
/// <param name="Room">The room of the face whose edge holds the junction.</param>
/// <param name="Sector">The sector of that face, in the coordinates of the room.</param>
/// <param name="Face">That face: a wall face, since only a vertical edge can hold the corner of another face.</param>
/// <param name="Corner">The corner of the sector that the edge stands on.</param>
/// <param name="Bottom">The height of the lower end of the edge, in world units relative to the room (256 per click).</param>
/// <param name="Top">The height of the upper end of the edge, in world units relative to the room.</param>
/// <param name="Heights">The heights of the corners of other faces inside the edge, lowest first, in world units relative to the room.</param>
/// <param name="Meeting">The faces whose corners lie inside the edge: the walls that meet it there, or the floors and ceilings when no wall does.</param>
public sealed record SeamFinding(
    Room Room,
    VectorInt2 Sector,
    SectorFace Face,
    SectorEdge Corner,
    int Bottom,
    int Top,
    IReadOnlyList<int> Heights,
    IReadOnlyList<SeamFace> Meeting)
{
    /// <summary>Gets whether a face of another room, across a portal, meets the edge.</summary>
    public bool IsAcrossPortal
        => Meeting.Any(face => face.Room != Room);

    /// <summary>Gets what is wrong, in a sentence that names the room, the sector, the face, the corner and the heights in clicks.</summary>
    public string Message
        => SeamText.Message(this);

    /// <summary>Gets how to fix it: give the face a corner at the heights (a subdivision), or match the heights of the neighbouring sectors.</summary>
    public string SuggestedFix
        => SeamText.Fix(this);
}
