#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>What the game makes of the color of a room sprite.</summary>
public enum RoomSpriteTint
{
    /// <summary>Nothing: each sprite has the colors of its picture.</summary>
    None,

    /// <summary>One brightness for the whole sprite.</summary>
    Brightness,

    /// <summary>The color tints the sprite.</summary>
    Color
}
