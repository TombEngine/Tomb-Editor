#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.RoomEnvironment;

/// <summary>
/// The tags of a room as the room options panel stores them: words without spaces, in lower case, in the order they were written.
/// </summary>
public static class RoomTags
{
    /// <summary>Reads tags from a text, as the tags box of the room options panel does: the words between spaces, each in lower case.</summary>
    /// <param name="text">The text; <see langword="null"/> is no tags.</param>
    /// <returns>The tags.</returns>
    public static List<string> Parse(string? text)
    {
        return [.. (text ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(static tag => tag.ToLowerInvariant())];
    }

    /// <summary>Finds the first tag of a list that a room cannot hold: an empty tag, or one with a space in it, which would read back as several tags.</summary>
    /// <param name="tags">The tags.</param>
    /// <returns>The tag (an empty text for a missing one), or <see langword="null"/> when every tag is one word.</returns>
    public static string? FindInvalid(IEnumerable<string?> tags)
    {
        foreach (string? tag in tags)
        {
            if (string.IsNullOrEmpty(tag) || tag.Any(char.IsWhiteSpace))
                return tag ?? string.Empty;
        }

        return null;
    }

    /// <summary>Tells whether a room has the tags of a search.</summary>
    /// <param name="roomTags">The tags of the room.</param>
    /// <param name="wanted">The tags of the search. One that is named twice counts twice, so no room has all of them then.</param>
    /// <param name="all">Whether the room needs all the tags; otherwise one is enough.</param>
    /// <returns><see langword="true"/> when the room has them.</returns>
    public static bool Match(IEnumerable<string> roomTags, IReadOnlyCollection<string> wanted, bool all)
    {
        int found = roomTags.Intersect(wanted).Count();

        return all ? found == wanted.Count : found > 0;
    }
}
