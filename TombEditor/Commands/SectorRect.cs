#nullable enable

using Nickelony.Toolkit.Commands;
using System.ComponentModel;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Commands;

/// <summary>A rectangle of sectors in the coordinates of one room: the corners are inclusive, and the sector (0, 0) is the corner of the room that has the lowest X and Z.</summary>
/// <param name="X0">The lowest X of the rectangle.</param>
/// <param name="Z0">The lowest Z of the rectangle.</param>
/// <param name="X1">The highest X of the rectangle.</param>
/// <param name="Z1">The highest Z of the rectangle.</param>
public sealed record SectorRect(
    [property: Description("The lowest X of the rectangle, in sectors.")] int X0,
    [property: Description("The lowest Z of the rectangle, in sectors.")] int Z0,
    [property: Description("The highest X of the rectangle, in sectors.")] int X1,
    [property: Description("The highest Z of the rectangle, in sectors.")] int Z1)
{
    /// <summary>
    /// Makes the rectangle of an area of the editor.
    /// </summary>
    /// <param name="area">The area, in the sectors of a room.</param>
    /// <returns>The rectangle.</returns>
    internal static SectorRect From(RectangleInt2 area)
        => new(area.X0, area.Y0, area.X1, area.Y1);

    /// <summary>
    /// Checks that the rectangle is not empty and lies inside a room, and gives it as an area of the editor.
    /// </summary>
    /// <param name="slot">The slot of the room, for the message.</param>
    /// <param name="room">The room.</param>
    /// <returns>The area.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The rectangle is empty or not inside the room.</exception>
    internal RectangleInt2 ToArea(int slot, Room room)
    {
        string described = $"({X0}, {Z0})-({X1}, {Z1})";

        if (X0 > X1 || Z0 > Z1)
            throw new CommandInvalidArgumentsException($"The area {described} is empty: the lowest corner must not be above the highest.");

        if (X0 < 0 || Z0 < 0 || X1 >= room.NumXSectors || Z1 >= room.NumZSectors)
        {
            throw new CommandInvalidArgumentsException(
                $"The area {described} is not inside room {slot}, which has the sectors (0, 0)-({room.NumXSectors - 1}, {room.NumZSectors - 1}).");
        }

        return new RectangleInt2(X0, Z0, X1, Z1);
    }
}
