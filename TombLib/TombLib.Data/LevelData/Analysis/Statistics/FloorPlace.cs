#nullable enable

using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>The bottom of the open space at a sector, with that space up to the ceiling that closes it, which can be in a room further up.</summary>
/// <param name="column">The open space at the middle of the sector.</param>
internal sealed class FloorPlace(ColumnSpan column)
{
    // Three clicks, which Lara needs to stand.
    private const float LeastHeight = 3.0f * Level.FullClickHeight;

    /// <summary>Gets the open space at the middle of the sector.</summary>
    public ColumnSpan Column { get; } = column;

    /// <summary>Gets whether Lara can stand here on dry ground; otherwise it is under water or too low.</summary>
    public bool IsFloor { get; } = !column.FloorCell.IsWater && column.Height >= LeastHeight;

    /// <summary>Gets the sector of the floor.</summary>
    public RoomCell Cell
        => Column.FloorCell;

    /// <summary>Gets the room of the floor.</summary>
    public Room Room
        => Column.FloorCell.Room;

    /// <summary>Gets the room between the floor and the ceiling, in clicks.</summary>
    public double Headroom
        => Column.Height / Level.FullClickHeight;

    /// <summary>Gets whether the floor is square and level.</summary>
    public bool HasLevelFloor
        => IsLevel(Column.FloorCell.Floor);

    /// <summary>Gets whether the ceiling is square and level.</summary>
    public bool HasLevelCeiling
        => IsLevel(Column.CeilingCell.Ceiling);

    private static bool IsLevel(SurfaceShape shape)
        => shape.HeightAt(0.0f, 0.0f) == shape.HeightAt(1.0f, 1.0f) && shape.HeightAt(1.0f, 0.0f) == shape.HeightAt(0.0f, 1.0f) && shape.HeightAt(0.0f, 0.0f) == shape.HeightAt(1.0f, 0.0f);
}
