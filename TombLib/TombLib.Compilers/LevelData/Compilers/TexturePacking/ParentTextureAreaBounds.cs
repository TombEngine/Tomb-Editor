#nullable enable

using System.Collections.Generic;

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

    /// <summary>Gets a value that says whether a parent area can take an incoming area: it holds it, or the two overlap and both together are small enough.</summary>
    /// <param name="area">The area of the parent.</param>
    /// <param name="rect">The incoming area.</param>
    /// <param name="maxJoinedSize">The largest side that both together may have when they only overlap, in pixels; zero when the parent has to hold the area.</param>
    public static bool CanTake(Rectangle2 area, Rectangle2 rect, int maxJoinedSize)
    {
        if (area.Contains(rect))
            return true;

        Rectangle2 overlap = rect.Intersect(area);
        Rectangle2 joined = rect.Union(area);

        return overlap.Width > 0 && overlap.Height > 0 && joined.Width <= maxJoinedSize && joined.Height <= maxJoinedSize;
    }
}
