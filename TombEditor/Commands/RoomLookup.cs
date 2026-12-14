#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>
/// Finds a room by its slot in <c>Level.Rooms</c>, for the cores of every command group.
/// </summary>
internal static class RoomLookup
{
    /// <summary>
    /// Gets the room in a slot.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="slot">The slot in <c>Level.Rooms</c>.</param>
    /// <returns>The room.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The slot is outside the list or has no room.</exception>
    public static Room Get(Level level, int slot)
    {
        Room?[] rooms = level.Rooms;

        if (slot < 0 || slot >= rooms.Length || rooms[slot] is not { } room)
            throw new CommandInvalidArgumentsException($"Room {slot} does not exist. Pass the slot of a room of the level, from 0 to {rooms.Length - 1}.");

        return room;
    }

    /// <summary>
    /// Gets the slot of a room.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="room">The room.</param>
    /// <returns>The slot in <c>Level.Rooms</c>.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The room is not a room of the level.</exception>
    public static int GetSlot(Level level, Room room)
    {
        int slot = Array.IndexOf(level.Rooms, room);

        return slot >= 0 ? slot : throw new CommandInvalidArgumentsException($"The room {room.Name} is not a room of the level.");
    }
}
