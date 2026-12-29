#nullable enable

using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// What an edit does to the ghost blocks, once it passed the checks.
/// </summary>
internal sealed class GhostBlockEditPlan
{
    /// <summary>Gets the ghost blocks to add, which have their shape already.</summary>
    public List<GhostBlockAdditionPlan> Additions { get; } = [];

    /// <summary>Gets the ghost blocks that get another shape.</summary>
    public List<GhostBlockChangePlan> Changes { get; } = [];
}

/// <summary>A ghost block to add.</summary>
/// <param name="Room">The room.</param>
/// <param name="Sector">The sector of the room, with the size that it has after the edit.</param>
/// <param name="GhostBlock">The ghost block, which is in no room yet.</param>
internal sealed record GhostBlockAdditionPlan(Room Room, VectorInt2 Sector, GhostBlockInstance GhostBlock);

/// <summary>A change of a ghost block.</summary>
/// <param name="GhostBlock">The ghost block.</param>
/// <param name="Shape">The shape that it gets.</param>
internal sealed record GhostBlockChangePlan(GhostBlockInstance GhostBlock, GhostBlockShape Shape);

/// <summary>The shape of a ghost block.</summary>
/// <param name="Floor">The offsets of the floor.</param>
/// <param name="Ceiling">The offsets of the ceiling.</param>
/// <param name="HasWallHalf">Whether the main half of the diagonal is a wall.</param>
internal sealed record GhostBlockShape(SectorSurface Floor, SectorSurface Ceiling, bool HasWallHalf);
