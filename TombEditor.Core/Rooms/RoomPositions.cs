using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>The positions of rooms in the level.</summary>
public static class RoomPositions
{
    /// <summary>Moves rooms.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="delta">The distance: sectors in X and Z, world units in Y.</param>
    /// <returns>
    /// The rooms whose geometry depends on the move, for the caller to rebuild: the moved ones that a portal connects to a room that stays, and those rooms with their flip rooms.
    /// </returns>
    public static IReadOnlyCollection<Room> Move(IReadOnlySet<Room> rooms, VectorInt3 delta)
    {
        foreach (Room room in rooms)
            room.Position += delta;

        var changed = new HashSet<Room>();

        foreach (Room room in rooms)
        {
            bool isAtARoomThatStays = false;

            foreach (PortalInstance portal in room.Portals)
            {
                if (rooms.Contains(portal.AdjoiningRoom))
                    continue;

                // Its flip room has the same portal.
                changed.UnionWith(portal.AdjoiningRoom.Versions);
                isAtARoomThatStays = true;
            }

            if (isAtARoomThatStays)
                changed.Add(room);
        }

        return changed;
    }
}
