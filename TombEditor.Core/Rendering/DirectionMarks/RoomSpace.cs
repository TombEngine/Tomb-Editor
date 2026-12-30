using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Rendering.DirectionMarks;

/// <summary>The space around the objects of a room, asked in positions of that room. A flip room sees the other rooms of its flip group.</summary>
/// <param name="room">The room.</param>
internal sealed class RoomSpace(Room room)
{
    /// <summary>Gets the rooms, with the flip maps that are on.</summary>
    public LevelSpace Space { get; } = new(room.Level, room.IsAlternate ? new HashSet<int> { room.AlternateGroup } : null);

    /// <summary>Gets the height of the floor below a position, or <see langword="null"/> in a wall.</summary>
    /// <param name="position">The position in the room.</param>
    /// <returns>The height in the room.</returns>
    public float? GetFloor(Vector3 position)
        => GetCell(position) is var (cell, fraction) && !cell.IsSolidAt(fraction.X, fraction.Y) ? Space.ColumnAt(cell, fraction.X, fraction.Y).Floor - room.WorldPos.Y : null;

    /// <summary>Tells whether a position is in open space, seen from the room.</summary>
    /// <param name="position">The position in the room.</param>
    /// <returns><see langword="false"/> in a wall, below a floor or above a ceiling.</returns>
    public bool IsOpen(Vector3 position)
        => GetCell(position) is var (cell, fraction) && Space.Locate(cell, fraction.X, fraction.Y, position.Y + room.WorldPos.Y) is not null;

    private (RoomCell Cell, Vector2 Fraction)? GetCell(Vector3 position)
    {
        Vector2 sectors = new Vector2(position.X, position.Z) / Level.SectorSizeUnit;
        var sector = new VectorInt2((int)MathF.Floor(sectors.X), (int)MathF.Floor(sectors.Y));

        return Space.CellOf(room, sector.X, sector.Y) is { } cell ? (cell, sectors - new Vector2(sector.X, sector.Y)) : null;
    }
}
