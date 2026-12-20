#nullable enable

namespace TombEditor.Commands.TextViews;

/// <summary>
/// The Queries that draw a room as text, so an agent sees its shape without an image: a top-down map (<c>rooms.map</c>) and a side section
/// (<c>rooms.section</c>). Each one reads the room when it runs, changes nothing, and answers a fingerprint of its values.
/// </summary>
/// <remarks>
/// A slot that names no room, or an area, a row or a range outside the room, throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>. The answers are
/// bounded: a map draws at most 32 by 32 sectors and lists at most 100 objects, a section at most 64 sectors and 64 rows, and each answer says what it left out.
/// </remarks>
public interface ITextViewServices
{
    /// <summary>Draws a room from above.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The map.</returns>
    RoomMapResult Map(RoomMapArguments arguments);

    /// <summary>Draws a vertical cut through a row or a column of a room.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The section.</returns>
    RoomSectionResult Section(RoomSectionArguments arguments);
}
