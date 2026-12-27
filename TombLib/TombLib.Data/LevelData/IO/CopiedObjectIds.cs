#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.IO;

/// <summary>
/// The numbers that stand for the objects of a level in a copy of some of them (<see cref="Prj2Writer.SaveToPrj2OnlyObjects"/>): the room in the low bits and a part of the hash code of the object
/// above them, so that a paste finds the target of a copied trigger again after other objects came or went. In another run of the program the same numbers can mean other objects
/// (<see cref="Prj2Loader.Settings.IgnoreObjectLinks"/>).
/// </summary>
internal static class CopiedObjectIds
{
    private const int RoomBits = 10;
    private const int HashMask = 0x3FFFFF;

    /// <summary>Gives every object of a room its own number. An object whose number is taken by one before it gets the next free one.</summary>
    /// <param name="room">The room.</param>
    /// <param name="roomIndex">The slot of the room in the level.</param>
    public static Dictionary<int, ObjectInstance> OfRoom(Room room, int roomIndex)
    {
        var ids = new Dictionary<int, ObjectInstance>();

        foreach (PositionBasedObjectInstance instance in room.Objects)
        {
            int hash = instance.GetHashCode() & HashMask;

            while (!ids.TryAdd((hash << RoomBits) | roomIndex, instance))
                hash = (hash + 1) & HashMask;
        }

        return ids;
    }

    /// <summary>Finds the object of a number in the level.</summary>
    /// <param name="level">The level.</param>
    /// <param name="id">The number of a copied object or of the target of a copied trigger.</param>
    /// <returns>The object, or <see langword="null"/> when it is not in its room any more.</returns>
    public static ObjectInstance? Find(Level level, int id)
    {
        int roomIndex = id & ((1 << RoomBits) - 1);

        return level.Rooms[roomIndex] is { } room ? OfRoom(room, roomIndex).GetValueOrDefault(id) : null;
    }
}
