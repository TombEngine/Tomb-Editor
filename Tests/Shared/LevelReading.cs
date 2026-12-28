using TombEditor.Extensions;

namespace TombEditor.Tests;

/// <summary>
/// Reads the open level and the data of an extension in a test that has no other thread, where the content is there at once.
/// </summary>
internal static class LevelReading
{
    public static LevelContent? Read(this IOpenLevel level)
        => level.ReadAsync().GetAwaiter().GetResult();

    public static RoomSectors? ReadSectors(this IOpenLevel level, RoomId room)
        => level.ReadSectorsAsync(room).GetAwaiter().GetResult();

    public static OwnLevelData? Read(this IOwnLevelData data)
        => data.ReadAsync().GetAwaiter().GetResult();
}
