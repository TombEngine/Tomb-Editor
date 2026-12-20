#nullable enable

using Nickelony.Toolkit.Commands;
using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>The check of the commands that take one sector of a room by its column and row.</summary>
internal static class RoomSectors
{
    /// <summary>Checks that a sector lies inside a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The column of the sector, from 0.</param>
    /// <param name="z">The row of the sector, from 0.</param>
    /// <exception cref="CommandInvalidArgumentsException">The sector is outside the room.</exception>
    public static void EnsureInside(Room room, int x, int z)
    {
        if (room.CoordinateInvalid(x, z))
            throw new CommandInvalidArgumentsException($"The sector ({x}, {z}) is outside the room, which has {room.NumXSectors} by {room.NumZSectors} sectors.");
    }
}
