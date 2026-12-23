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

    /// <summary>Checks that a sector lies inside a room, with a message that names the slot of the room.</summary>
    /// <param name="slot">The slot of the room, for the message.</param>
    /// <param name="room">The room.</param>
    /// <param name="x">The column of the sector, from 0.</param>
    /// <param name="z">The row of the sector, from 0.</param>
    /// <param name="what">What the sector is, for the message, for example <c>The sector of the enemy</c>.</param>
    /// <exception cref="CommandInvalidArgumentsException">The sector is outside the room.</exception>
    public static void EnsureInside(int slot, Room room, int x, int z, string what = "The sector")
    {
        if (room.CoordinateInvalid(x, z))
        {
            throw new CommandInvalidArgumentsException(
                $"{what} ({x}, {z}) is not inside room {slot}, which has the sectors (0, 0)-({room.NumXSectors - 1}, {room.NumZSectors - 1}).");
        }
    }
}
