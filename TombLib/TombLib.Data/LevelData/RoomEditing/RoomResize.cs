#nullable enable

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

    /// <summary>Gets the largest size of a room on each axis that the engine of a game version takes, in sectors with the border walls.</summary>
    /// <param name="version">The game version.</param>
    /// <returns>The size.</returns>
    public static int RecommendedDimensions(TRVersion.Game version)
        => TrCatalog.GetLimit(version, Limit.RoomDimensions);

    /// <summary>Gets the largest size of a room on each axis that a resize may give.</summary>
    /// <param name="recommended">The size that the engine takes (<see cref="RecommendedDimensions"/>).</param>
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
