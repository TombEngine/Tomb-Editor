#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>Selects the rooms of the level that a condition is true for.</summary>
/// <param name="editor">The editor whose level holds the rooms.</param>
public sealed class MatchingRooms(Editor editor)
{
    /// <summary>Selects the rooms. The selection stays as it was when the condition is true for none.</summary>
    /// <param name="matches">The condition.</param>
    /// <returns>The rooms that the condition is true for, in the order of their slots.</returns>
    public IReadOnlyList<Room> Select(Func<Room, bool> matches)
    {
        List<Room> rooms = [.. editor.Level.ExistingRooms.Where(matches)];

        if (rooms.Count > 0)
            editor.SelectRooms(rooms);

        return rooms;
    }
}
