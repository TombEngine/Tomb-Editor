using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Navigation;

/// <summary>
/// Finds the room that a look starts from when its camera is given by points: the rooms that a look draws through portals are reached from that room.
/// </summary>
public static class LookRooms
{
    /// <summary>Finds the room whose space holds a point.</summary>
    /// <remarks>
    /// The space of a room is the box over its sectors, walls included, from its lowest floor to its highest ceiling. Flip rooms are left out, so a point finds the room of the level as it is
    /// with every flip map off. Where boxes overlap (a room above another, sharing a floor height), the first room in slot order wins.
    /// </remarks>
    /// <param name="level">The level.</param>
    /// <param name="point">The point, in world units.</param>
    /// <returns>The room, or <see langword="null"/> when no room holds the point.</returns>
    public static Room? Holding(Level level, Vector3 point)
    {
        foreach (Room? room in level.Rooms)
        {
            if (room is null || room.IsAlternate)
                continue;

            Vector3 origin = room.WorldPos;
            float x1 = origin.X + room.NumXSectors * Level.SectorSizeUnit;
            float z1 = origin.Z + room.NumZSectors * Level.SectorSizeUnit;
            float floor = origin.Y + room.GetLowestCorner();
            float ceiling = origin.Y + room.GetHighestCorner();

            if (point.X >= origin.X && point.X < x1 && point.Z >= origin.Z && point.Z < z1 && point.Y >= floor && point.Y <= ceiling)
                return room;
        }

        return null;
    }
}
