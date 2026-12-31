#nullable enable

namespace TombLib.LevelData.Compilers;

/// <summary>What both compilers write alike at the head of a compiled room: where it lies and its place in a flip pair.</summary>
internal static class CompiledRoomHeader
{
    /// <summary>Gets the position and the vertical extent of a room in world units, Y pointing down.</summary>
    public static tr_room_info InfoOf(Room room) => new()
    {
        X = room.WorldPos.X,
        Z = room.WorldPos.Z,
        YTop = -(room.WorldPos.Y + room.GetHighestCorner()),
        YBottom = -(room.WorldPos.Y + room.GetLowestCorner())
    };

    /// <summary>Gets the place of a room in a flip pair: the flipped room, its base room, or neither.</summary>
    public static AlternateKind AlternateKindOf(Room room)
    {
        if (!room.Alternated)
            return AlternateKind.NotAlternated;

        if (room.AlternateBaseRoom is not null)
            return AlternateKind.AlternateRoom;

        return room.AlternateRoom is not null ? AlternateKind.BaseRoom : AlternateKind.NotAlternated;
    }
}
