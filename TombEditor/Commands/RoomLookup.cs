#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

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
    /// Gets the room in a slot for a query that reads the level with every flip map off, which refuses a flip room and names its base room.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="slot">The slot in <c>Level.Rooms</c>.</param>
    /// <param name="reader">What reads the level, for the message, for example <c>The spatial queries read</c>.</param>
    /// <returns>The room, which is no flip room.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The slot is outside the list, has no room, or holds a flip room.</exception>
    public static Room GetBase(Level level, int slot, string reader)
    {
        Room room = Get(level, slot);

        if (room.AlternateBaseRoom is { } baseRoom)
        {
            int baseSlot = GetSlot(level, baseRoom);

            throw new CommandInvalidArgumentsException($"Room {slot} is the flip room of room {baseSlot}. {reader} the level with every flip map off: pass room {baseSlot}.");
        }

        return room;
    }

    /// <summary>
    /// Gets the room in a slot for a query that reads one version of each room, and refuses the other version.
    /// </summary>
    /// <param name="space">The space with the versions that the query reads.</param>
    /// <param name="slot">The slot in <c>Level.Rooms</c>.</param>
    /// <param name="reader">What reads the level, for the message, for example <c>The spatial queries read</c>.</param>
    /// <returns>The room, which the space holds.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The slot is outside the list, has no room, or holds the other version of a room.</exception>
    public static Room GetIn(LevelSpace space, int slot, string reader)
    {
        Room room = Get(space.Level, slot);
        Room version = space.VersionOf(room);

        if (version == room)
            return room;

        return room.AlternateBaseRoom is not null
            ? GetBase(space.Level, slot, reader)
            : throw new CommandInvalidArgumentsException($"The flip map of group {room.AlternateGroup} is on, so room {GetSlot(space.Level, version)} is there instead of room {slot}. Pass room {GetSlot(space.Level, version)}.");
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
