using System;

namespace TombEditor.Rooms;

/// <summary>The name of the copy of a room: "Hall (copy)", and "Hall (copy 2)" for the copy of that copy instead of "Hall (copy) (copy)".</summary>
public static class RoomCopyName
{
    private const string Suffix = " (copy";

    /// <summary>Gives the name of a copy.</summary>
    /// <param name="name">The name of the room that is copied.</param>
    /// <returns>The name with the next number, or with "(copy)" when it is not the name of a copy.</returns>
    public static string Of(string name)
    {
        int start = name.IndexOf(Suffix, StringComparison.Ordinal);

        if (start < 0)
            return name + Suffix + ")";

        int end = name.IndexOf(')', start);

        // A suffix without its bracket starts over.
        if (end < 0)
            return name[..start] + Suffix + ")";

        int number = int.TryParse(name.AsSpan(start + Suffix.Length, end - start - Suffix.Length), out int previous) ? previous + 1 : 2;

        return $"{name[..start]}{Suffix} {number})";
    }
}
