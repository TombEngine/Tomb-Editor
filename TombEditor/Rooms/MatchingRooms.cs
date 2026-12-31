#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Navigation;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Workbench.Commands;

namespace TombEditor.Rooms;

/// <summary>Selects the rooms of the level that a condition is true for.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="navigation">Selects rooms for the user.</param>
public sealed class MatchingRooms(LevelSession session, RoomNavigation navigation)
{
    /// <summary>Selects the rooms. The selection stays as it was when the condition is true for none.</summary>
    /// <param name="matches">The condition.</param>
    /// <returns>The rooms that the condition is true for, in the order of their slots.</returns>
    public IReadOnlyList<Room> Select(Func<Room, bool> matches)
    {
        List<Room> rooms = [.. session.Level.ExistingRooms.Where(matches)];

        if (rooms.Count > 0)
            navigation.SelectRooms(rooms);

        return rooms;
    }

    /// <summary>Gets the end of a command that selects rooms. The user sees that nothing happened, so there is no message.</summary>
    /// <param name="selected">What <see cref="Select"/> found.</param>
    /// <returns>How it ended.</returns>
    public static CommandEnd GetEnd(IReadOnlyList<Room> selected)
        => selected.Count > 0 ? CommandEnd.Done : CommandEnd.NotPossible("No room matches, so the selection stays as it was.");
}
