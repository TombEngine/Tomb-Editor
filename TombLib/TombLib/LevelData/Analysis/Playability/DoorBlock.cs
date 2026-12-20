#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>A sector of a room, by the room and the coordinates of the sector in it, before wall portals are followed.</summary>
/// <param name="Room">The room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
public readonly record struct RoomSector(Room Room, int X, int Z);

/// <summary>
/// The sectors that a closed door turns into walls, as the engines close them: the sector behind the door, and when that sector is a wall portal, the sector of the door in the
/// room beyond, so the doorway is shut from both sides.
/// </summary>
/// <remarks>
/// <c>Door_Initialise</c> in TRX <c>game/objects/general/door.c</c> and <c>InitializeDoor</c> in TombEngine <c>Objects/Generic/Doors/generic_doors.cpp</c> take the sector one step from
/// the door against the way it faces (a door turned 0 degrees shuts the sector on its -Z side, 180 degrees +Z, 90 degrees -X, any other angle +X), make it a wall while the door is
/// shut, and do the same to the sector under the door in the room that the wall portal of that sector leads to. The angle is compared as the compilers write it, in 65536ths of a
/// turn (<c>LevelCompilerClassicTR.PrepareItems</c>).
/// </remarks>
public static class DoorBlock
{
    /// <summary>Gets the sectors that a door shuts.</summary>
    /// <param name="door">The door, in a room of the level.</param>
    /// <returns>The sectors: none when the door is in no room or the sector behind it is outside the room; the sector of a flip room is given as the sector of its base room.</returns>
    public static IReadOnlyList<RoomSector> SectorsOf(MoveableInstance door)
    {
        if (door.Room is not { } doorRoom)
            return [];

        Room room = LevelSpace.BaseOf(doorRoom);
        VectorInt2 position = door.SectorPosition;
        VectorInt2 behind = position + OffsetOf(door.RotationY);

        if (room.CoordinateInvalid(behind))
            return [];

        var sectors = new List<RoomSector> { new(room, behind.X, behind.Y) };

        if (room.Sectors[behind.X, behind.Y].WallPortal?.AdjoiningRoom is { } adjoining)
        {
            Room beyond = LevelSpace.BaseOf(adjoining);
            VectorInt2 local = room.SectorPos + position - beyond.SectorPos;

            if (!beyond.CoordinateInvalid(local))
                sectors.Add(new RoomSector(beyond, local.X, local.Y));
        }

        return sectors;
    }

    /// <summary>Gets the step from a door to the sector it shuts, for its angle about the vertical axis.</summary>
    /// <param name="rotationY">The angle of the door, in degrees.</param>
    /// <returns>The step on X and Z, in sectors.</returns>
    public static VectorInt2 OffsetOf(float rotationY)
    {
        double angle = Math.Round(rotationY * (65536.0 / 360.0));
        int units = (int)Math.Max(0.0, Math.Min(ushort.MaxValue, angle));

        return units switch
        {
            0 => new VectorInt2(0, -1),
            32768 => new VectorInt2(0, 1),
            16384 => new VectorInt2(-1, 0),
            _ => new VectorInt2(1, 0)
        };
    }
}
