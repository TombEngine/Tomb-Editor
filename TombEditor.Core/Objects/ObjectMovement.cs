using System;
using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>The rules for the position that a dragged object gets.</summary>
public static class ObjectMovement
{
    /// <summary>Rounds a position to a grid, along each axis on which the object moves; it keeps its place on the others.</summary>
    /// <param name="target">The position that the object is dragged to.</param>
    /// <param name="current">The position of the object.</param>
    /// <param name="precision">The distance of the grid along each axis, or 0 for none.</param>
    /// <returns>The rounded position.</returns>
    public static Vector3 Snap(Vector3 target, Vector3 current, Vector3 precision)
        => new(Snap(target.X, current.X, precision.X), Snap(target.Y, current.Y, precision.Y), Snap(target.Z, current.Z, precision.Z));

    /// <summary>Tells whether a position is over a sector of a room that is no wall.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The position in the room.</param>
    /// <returns><see langword="true"/> when an object can stand there.</returns>
    public static bool IsInside(Room room, Vector3 position)
    {
        float x = MathF.Floor(position.X / Level.SectorSizeUnit);
        float z = MathF.Floor(position.Z / Level.SectorSizeUnit);

        return x >= 0.0f && x <= room.NumXSectors - 1 && z >= 0.0f && z <= room.NumZSectors - 1 && !room.Sectors[(int)x, (int)z].IsAnyWall;
    }

    private static float Snap(float target, float current, float precision)
        => precision > 0.0f && target != current ? MathF.Round(target / precision) * precision : target;
}
