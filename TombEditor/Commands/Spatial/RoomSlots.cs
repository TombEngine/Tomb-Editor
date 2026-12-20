#nullable enable

using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Commands.Spatial;

/// <summary>The slots of the rooms of a level, read once for one answer.</summary>
internal sealed class RoomSlots
{
    private readonly Dictionary<Room, int> _slots = new(ReferenceEqualityComparer.Instance);

    /// <summary>Initializes a new instance of the <see cref="RoomSlots"/> class.</summary>
    /// <param name="level">The level.</param>
    public RoomSlots(Level level)
    {
        for (int slot = 0; slot < level.Rooms.Length; slot++)
        {
            if (level.Rooms[slot] is { } room)
                _slots[room] = slot;
        }
    }

    /// <summary>Gets the slot of a room of the level.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The slot.</returns>
    public int this[Room room]
        => _slots[room];
}
