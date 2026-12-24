#nullable enable

using System;
using System.Linq;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.RoomEditing;

/// <summary>
/// The rules of the Resize room window: how many sectors each side of a room grows or shrinks by, the area that the room gets, and the limits of its size. Each side moves by a whole number of
/// sectors, a positive number outwards and a negative one inwards; the size counts the border wall sectors.
/// </summary>
public static class RoomResize
{
    /// <summary>The smallest size of a room on each axis, in sectors with the border walls: one sector inside its walls.</summary>
    public const int MinDimensions = 3;

    /// <summary>The largest size of a room on each axis when rooms larger than the engine allows are permitted, in sectors.</summary>
    public const int MaxOversizedDimensions = 255;

    /// <summary>Gets the largest size of a room on each axis that a resize may give.</summary>
    /// <param name="recommended">The size that the engine takes (<see cref="Limit.RoomDimensions"/>).</param>
    /// <param name="allowOversized">Whether a larger room is permitted, as the check box of the window does.</param>
    /// <returns>The size, in sectors with the border walls.</returns>
    public static int MaxDimensions(int recommended, bool allowOversized)
        => allowOversized ? MaxOversizedDimensions : recommended;

    /// <summary>Gets the area that a room gets, in the sector coordinates of the room before the resize.</summary>
    /// <param name="size">The size of the room, in sectors.</param>
    /// <param name="sides">How far each side moves.</param>
    /// <returns>The area, which starts below 0 on a side that grows.</returns>
    public static RectangleInt2 NewArea(VectorInt2 size, RoomSides sides)
        => new(-sides.West, -sides.South, size.X + sides.East - 1, size.Y + sides.North - 1);

    /// <summary>Gets how far one side of a room may move while the side across from it moves by a given number of sectors, as the window limits its boxes.</summary>
    /// <param name="size">The size of the room along the axis of the side, in sectors.</param>
    /// <param name="opposite">How far the side across moves.</param>
    /// <param name="maxDimensions">The largest size of the room (<see cref="MaxDimensions"/>).</param>
    /// <returns>The smallest and the largest move of the side.</returns>
    public static (int Min, int Max) SideRange(int size, int opposite, int maxDimensions)
        => (MinDimensions - size - opposite, maxDimensions - size - opposite);

    /// <summary>Takes back what two opposite sides grow too much for the largest size of a room: first from the higher side, then from the lower one, and what the room itself has too much from
    /// the higher side.</summary>
    /// <param name="size">The size of the room along the axis of the sides, in sectors.</param>
    /// <param name="low">How far the side of the lower coordinate moves.</param>
    /// <param name="high">How far the side of the higher coordinate moves.</param>
    /// <param name="maxDimensions">The largest size of the room (<see cref="MaxDimensions"/>).</param>
    /// <returns>How far the two sides may move, which is what was asked for when the room is not too large.</returns>
    public static (int Low, int High) FitSides(int size, int low, int high, int maxDimensions)
    {
        int excess = Math.Max(size + low + high - maxDimensions, 0);
        int fromHigh = Math.Min(excess, Math.Max(high, 0));
        int fromLow = Math.Min(excess - fromHigh, Math.Max(low, 0));

        return (low - fromLow, high - (excess - fromLow));
    }

    /// <summary>
    /// Tells whether a portal in a wall or a trigger of a room lies outside the border walls that a resize gives it. A portal in a border wall that stays counts as well; one in the floor or the
    /// ceiling never does.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The area that the room gets, in its present sectors and with the border walls.</param>
    /// <returns><see langword="true"/> when there is such a portal or trigger.</returns>
    public static bool RemovesPortalsOrTriggers(Room room, RectangleInt2 area)
    {
        RectangleInt2 inside = area.Inflate(-1);

        return room.Portals.Any(portal => portal.Direction is not (PortalDirection.Floor or PortalDirection.Ceiling) && !inside.Contains(portal.Area))
            || room.Triggers.Any(trigger => !inside.Contains(trigger.Area));
    }

    /// <summary>Tells whether an area is at least as large as the engine takes on an axis, for which the window warns.</summary>
    /// <param name="area">The new area of the room (<see cref="NewArea"/>).</param>
    /// <param name="recommended">The size that the engine takes.</param>
    /// <returns><see langword="true"/> when the area is too large for the engine.</returns>
    public static bool IsOversized(RectangleInt2 area, int recommended)
        => area.Width >= recommended || area.Height >= recommended;
}

/// <summary>How far each side of a room moves in a resize, in sectors: a positive number grows the room on that side and a negative one shrinks it.</summary>
/// <param name="West">The side of the lower X.</param>
/// <param name="East">The side of the higher X.</param>
/// <param name="South">The side of the lower Z.</param>
/// <param name="North">The side of the higher Z.</param>
public readonly record struct RoomSides(int West, int East, int South, int North)
{
    /// <summary>Gets whether no side moves.</summary>
    public bool IsNone
        => West == 0 && East == 0 && South == 0 && North == 0;
}
