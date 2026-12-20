#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Building;

/// <summary>
/// The new floors of an area of a room that a building block planned: every sector of the area with the heights of its four floor corners, and the flags that the
/// block adds to them. A plan is checked when it is made; <see cref="ApplyTo"/> only writes it.
/// </summary>
/// <param name="Area">The sectors that the plan changes, in the room.</param>
/// <param name="Floors">The new floor of every sector of the area.</param>
/// <param name="AddedFlags">The flags that every sector of the area gets, or <see cref="SectorFlags.None"/>.</param>
public sealed record FloorPlan(RectangleInt2 Area, IReadOnlyList<PlannedFloor> Floors, SectorFlags AddedFlags = SectorFlags.None)
{
    /// <summary>
    /// Writes the floors and the flags into the sectors of a room. The diagonal split of each floor stays as it is (the planners take no sector that has one). The
    /// extra floor splits of a sector are kept at or below its new floor, as the editor does when it flattens a floor. The geometry of the room is not rebuilt: the
    /// caller rebuilds it and records the undo step.
    /// </summary>
    /// <param name="room">The room that the plan was made for.</param>
    public void ApplyTo(Room room)
    {
        foreach (PlannedFloor floor in Floors)
        {
            Sector sector = room.Sectors[floor.X, floor.Z];

            sector.Floor.XnZp = floor.Corners.XnZp;
            sector.Floor.XpZp = floor.Corners.XpZp;
            sector.Floor.XpZn = floor.Corners.XpZn;
            sector.Floor.XnZn = floor.Corners.XnZn;
            sector.FixHeights(SectorVerticalPart.QA);
            sector.Flags |= AddedFlags;
        }
    }
}
