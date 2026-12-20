#nullable enable

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>The open space of a column at one point: the solid floor below and the solid ceiling above, which can be in other rooms than the point.</summary>
/// <param name="FloorCell">The sector whose floor closes the column from below.</param>
/// <param name="Floor">The world height of that floor.</param>
/// <param name="CeilingCell">The sector whose ceiling closes the column from above.</param>
/// <param name="Ceiling">The world height of that ceiling.</param>
public readonly record struct ColumnSpan(RoomCell FloorCell, float Floor, RoomCell CeilingCell, float Ceiling)
{
    /// <summary>Gets the room between the floor and the ceiling, in world units.</summary>
    public float Height
        => Ceiling - Floor;
}
