#nullable enable

using System.Linq;
using TombEditor.Commands;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Rooms;

/// <summary>The room slots of a level that are free for new rooms. A command that makes rooms refuses before it changes anything when there are too few.</summary>
public static class FreeRoomSlots
{
    /// <summary>The words of the refusal of every command that makes a room when the level has no free slot.</summary>
    public const string FullLevelMessage = "Maximum amount of rooms reached. Can't create new room.";

    /// <summary>Tells whether a level has free slots for a number of rooms.</summary>
    /// <param name="level">The level.</param>
    /// <param name="count">The number of rooms.</param>
    /// <returns><see langword="true"/> when there are at least that many free slots.</returns>
    public static bool Has(Level level, int count)
        => level.Rooms.Count(static room => room is null) >= count;

    /// <summary>Refuses a command for which a level has too few free slots.</summary>
    /// <param name="level">The level.</param>
    /// <param name="count">The number of rooms that the command makes.</param>
    /// <exception cref="CommandRefusedException">The level has fewer free slots.</exception>
    public static void Require(Level level, int count)
    {
        if (!Has(level, count))
            throw new CommandRefusedException(FullLevelMessage, PopupType.Error);
    }
}
