#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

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
    /// <param name="space">The space whose versions of the rooms the sectors are given in, or <see langword="null"/> for the base rooms.</param>
    /// <returns>The sectors: none when the door is in no room or the sector behind it is outside the room.</returns>
    public static IReadOnlyList<RoomSector> SectorsOf(MoveableInstance door, LevelSpace? space = null)
    {
        if (door.Room is not { } doorRoom)
            return [];

        Room room = space?.VersionOf(doorRoom) ?? LevelSpace.BaseOf(doorRoom);
        VectorInt2 position = door.SectorPosition;
        VectorInt2 behind = position + OffsetOf(door.RotationY);

        if (room.CoordinateInvalid(behind))
            return [];

        var sectors = new List<RoomSector> { new(room, behind.X, behind.Y) };

        if (room.Sectors[behind.X, behind.Y].WallPortal?.AdjoiningRoom is { } adjoining)
        {
            Room beyond = space?.VersionOf(adjoining) ?? LevelSpace.BaseOf(adjoining);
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
        => LevelSpace.OffsetOf(SideOf(rotationY));

    /// <summary>Gets the side of its sector that a door shuts, for its angle about the vertical axis.</summary>
    /// <param name="rotationY">The angle of the door, in degrees.</param>
    /// <returns>The side: negative Z at 0 degrees, negative X at 90, positive Z at 180 and positive X at any other angle.</returns>
    public static Direction SideOf(float rotationY)
    {
        double angle = Math.Round(rotationY * (65536.0 / 360.0));
        int units = (int)Math.Max(0.0, Math.Min(ushort.MaxValue, angle));

        return units switch
        {
            0 => Direction.NegativeZ,
            32768 => Direction.PositiveZ,
            16384 => Direction.NegativeX,
            _ => Direction.PositiveX
        };
    }

    /// <summary>Gets the angle that turns a door to shut a side of its sector, the inverse of <see cref="SideOf"/>.</summary>
    /// <param name="side">The side, one of the four axis directions.</param>
    /// <returns>The angle about the vertical axis, in degrees.</returns>
    public static float RotationOf(Direction side) => side switch
    {
        Direction.NegativeZ => 0.0f,
        Direction.NegativeX => 90.0f,
        Direction.PositiveZ => 180.0f,
        Direction.PositiveX => 270.0f,
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "A door shuts one of the four sides of its sector.")
    };
}
