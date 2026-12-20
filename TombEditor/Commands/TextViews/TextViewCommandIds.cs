#nullable enable

namespace TombEditor.Commands.TextViews;

/// <summary>
/// The ids of the Queries that draw a room as text: a top-down map and a side section. Each one reads the room and changes nothing.
/// </summary>
public static class TextViewCommandIds
{
    /// <summary>Draws a room from above as grids of text (<see cref="RoomMapArguments"/>, answering <see cref="RoomMapResult"/>).</summary>
    public const string Map = "rooms.map";

    /// <summary>Draws a vertical cut through a row or a column of a room as a grid of text (<see cref="RoomSectionArguments"/>, answering <see cref="RoomSectionResult"/>).</summary>
    public const string Section = "rooms.section";
}
