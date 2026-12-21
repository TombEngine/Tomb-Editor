#nullable enable

using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The area of a parent texture area as both texture managers grow it: it only grows, its children move with its corner, and an incoming area joins it
/// when the parent holds it or, where overlaps are allowed, when the two overlap and their union stays within a size.
/// </summary>
internal static class ParentTextureAreaBounds
{
    /// <summary>
    /// Gets the area a parent takes when it is set to a new area: the new one when it holds the old one, whose children are then moved so they keep
    /// their place in the texture, else the old one (a smaller area would cut off children).
    /// </summary>
    /// <param name="area">The area of the parent.</param>
    /// <param name="newArea">The area the parent is set to.</param>
    /// <param name="children">The children of the parent, or <see langword="null"/> before it has any.</param>
    public static Rectangle2 Grow(Rectangle2 area, Rectangle2 newArea, List<ChildTextureArea>? children)
    {
        if (newArea == area || !newArea.Contains(area))
            return area;

        if (children is not null && children.Count > 0)
        {
            var delta = area.Start - newArea.Start;
            foreach (var child in children)
                child.Shift(delta);
        }

        return newArea;
    }

    /// <summary>
    /// Gets whether a parent area can take an incoming area: it holds it, or overlaps are allowed and the two overlap with a union no larger than
    /// <paramref name="maxOverlappedSize"/> on each side.
    /// </summary>
    /// <param name="area">The area of the parent.</param>
    /// <param name="rect">The incoming area.</param>
    /// <param name="allowOverlaps">Whether an overlapping area may join the parent.</param>
    /// <param name="maxOverlappedSize">The largest side the union may have, in pixels.</param>
    public static bool CanTake(Rectangle2 area, Rectangle2 rect, bool allowOverlaps, uint maxOverlappedSize)
    {
        if (area.Contains(rect))
            return true;

        if (!allowOverlaps)
            return false;

        var intersection = rect.Intersect(area);

        if (intersection.Width > 0 && intersection.Height > 0)
        {
            var potentialNewArea = rect.Union(area);
            return potentialNewArea.Width <= maxOverlappedSize && potentialNewArea.Height <= maxOverlappedSize;
        }

        return false;
    }
}
