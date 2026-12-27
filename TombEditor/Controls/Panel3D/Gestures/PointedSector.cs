#nullable enable

using TombLib;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>The sector under the pointer in the 3D view.</summary>
/// <param name="Position">The sector in its room.</param>
/// <param name="Face">The face of the sector.</param>
internal readonly record struct PointedSector(VectorInt2 Position, SectorFace Face)
{
    /// <summary>Gets whether the pointer is over the floor or a wall that belongs to it, instead of the ceiling.</summary>
    public bool BelongsToFloor => Face.IsFloor() || Face.IsFloorWall();
}
