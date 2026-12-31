using System;
using System.Linq;
using TombLib.LevelData;
using TombLib.Rendering;

namespace TombEditor.Selection;

/// <summary>
/// The arrows that a click inside the selection steps through. A click steps through the edges and Ctrl+click through the corners, each ending with the whole face. A sector held
/// whole has the four edges (north, east, south, west) and the four corners (north-west first, clockwise). A diagonal half has its own arrows: its two edges and then the diagonal,
/// which tilts the half across it, and its three corners in the same clockwise order.
/// </summary>
public static class SelectionArrowCycle
{
    private static readonly ArrowType[] s_edges = [ArrowType.EdgeN, ArrowType.EdgeE, ArrowType.EdgeS, ArrowType.EdgeW];
    private static readonly ArrowType[] s_corners = [ArrowType.CornerNW, ArrowType.CornerNE, ArrowType.CornerSE, ArrowType.CornerSW];

    /// <summary>
    /// Gets the arrow after a click inside the selection: the next arrow of the clicked part, the whole face after the last one, and the first one after an arrow that the part does not
    /// step through.
    /// </summary>
    /// <param name="current">The arrow of the selection.</param>
    /// <param name="clicked">The part of the clicked sector that the selection holds: the whole sector or a diagonal half.</param>
    /// <param name="corners">Whether the click steps through the corners (Ctrl+click) instead of the edges.</param>
    /// <returns>The new arrow.</returns>
    public static ArrowType Next(ArrowType current, SectorPart clicked, bool corners)
    {
        ArrowType[] sequence = Sequence(clicked, corners);
        int index = Array.IndexOf(sequence, current);

        if (index < 0)
            return sequence[0];

        return index == sequence.Length - 1 ? ArrowType.EntireFace : sequence[index + 1];
    }

    // The arrows of a part before the whole face. The edge from a corner to the next one clockwise has the index of that corner (XnZp to XpZp is the north edge), so the edges at a
    // half's own corner are the one that starts there and the one that ends there; its diagonal corners are the corners beside its own.
    private static ArrowType[] Sequence(SectorPart part, bool corners)
    {
        if (!part.IsHalf)
            return corners ? s_corners : s_edges;

        int own = (int)part.Corner;
        int opposite = (own + 2) % 4;

        if (corners)
            return [.. s_corners.Where((_, corner) => corner != opposite)];

        int ending = (own + 3) % 4;
        ArrowType diagonal = own % 2 == 0 ? ArrowType.DiagonalNESW : ArrowType.DiagonalNWSE;
        return [s_edges[Math.Min(own, ending)], s_edges[Math.Max(own, ending)], diagonal];
    }
}
