#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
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
    /// <summary>The most rectangles that the cells argument of a sector command holds.</summary>
    public const int MaxCells = 256;

    /// <summary>
    /// Makes the rectangle of an area of the editor.
    /// </summary>
    /// <param name="area">The area, in the sectors of a room.</param>
    /// <returns>The rectangle.</returns>
    internal static SectorRect From(RectangleInt2 area)
        => new(area.X0, area.Y0, area.X1, area.Y1);

    /// <summary>
    /// Gives the cells argument of a region: <see langword="null"/> for a whole rectangle, which the area alone describes, or the rectangles that the region splits into.
    /// </summary>
    /// <param name="region">The sectors.</param>
    /// <returns>The rectangles, or <see langword="null"/>.</returns>
    internal static IReadOnlyList<SectorRect>? CellsOf(SectorRegion region)
        => region.IsWholeRectangle ? null : [.. region.ToRectangles().Select(From)];

    /// <summary>
    /// Checks the cells argument of a command against its area and gives the sectors that the command changes.
    /// </summary>
    /// <param name="area">The area that the command was given, already checked against the room.</param>
    /// <param name="cells">The cells argument, or <see langword="null"/> for every sector of the area.</param>
    /// <param name="slot">The slot of the room, for the message.</param>
    /// <param name="room">The room.</param>
    /// <returns>The sectors.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The cells are empty, too many, outside the room, or the area is not their bounds.</exception>
    internal static SectorRegion ToRegion(RectangleInt2 area, IReadOnlyList<SectorRect>? cells, int slot, Room room)
    {
        if (cells is null)
            return area;

        if (cells.Count == 0)
            throw new CommandInvalidArgumentsException("The cells hold no rectangle; leave them out to change every sector of the area.");

        if (cells.Count > MaxCells)
            throw new CommandInvalidArgumentsException($"The cells hold {cells.Count} rectangles; at most {MaxCells} can be given at once. Split the change into several calls.");

        SectorRegion region = SectorRegion.FromRectangles(cells.Select(cell => cell.ToArea(slot, room)));

        if (region.Bounds != area)
        {
            RectangleInt2 bounds = region.Bounds;

            throw new CommandInvalidArgumentsException(
                $"The area ({area.X0}, {area.Y0})-({area.X1}, {area.Y1}) must be the bounds of the cells, which are ({bounds.X0}, {bounds.Y0})-({bounds.X1}, {bounds.Y1}).");
        }

        return region;
    }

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
