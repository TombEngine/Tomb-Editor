using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>Finds the room that the camera is in.</summary>
internal static class RoomAtPosition
{
    /// <summary>Finds the first room whose bounds a position lies in. The bounds go from the outer side of the first wall to the inner side of the last one.</summary>
    /// <param name="level">The level.</param>
    /// <param name="position">The position in the level.</param>
    /// <param name="selectedRoom">The selected room, which decides whether base rooms or flip rooms count; without one both do.</param>
    /// <returns>The room, or <see langword="null"/> when the position lies in none.</returns>
    public static Room? Find(Level level, Vector3 position, Room? selectedRoom)
    {
        foreach (Room? room in level.Rooms)
        {
            if (room is null || (selectedRoom is not null && selectedRoom.IsAlternate != room.IsAlternate))
                continue;

            BoundingBox bounds = room.WorldBoundingBox;

            if (position.X >= bounds.Minimum.X && position.Y >= bounds.Minimum.Y && position.Z >= bounds.Minimum.Z
                && position.X <= bounds.Maximum.X && position.Y <= bounds.Maximum.Y && position.Z <= bounds.Maximum.Z)
            {
                return room;
            }
        }

        return null;
    }
}
