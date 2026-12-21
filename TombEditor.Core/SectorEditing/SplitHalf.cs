using System;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.SectorEditing;

/// <summary>One of the two triangles of a floor or ceiling that has a diagonal split.</summary>
public enum SplitHalf : byte
{
    /// <summary>The triangle that lies level at the height of one corner. On a diagonal wall it is the open half, the only one that is drawn.</summary>
    Flat,

    /// <summary>The triangle that follows the heights of its three corners. A diagonal wall has none.</summary>
    Sloped
}

/// <summary>Where the two halves of a split floor or ceiling lie and which corner heights shape them, as the room geometry builds them.</summary>
public static class SplitHalves
{
    /// <summary>
    /// Gets the corner at the right angle of a half, away from the diagonal. The sloped half's is the corner that the split names; the flat half's is the opposite one, and its height is
    /// the height of the whole flat half.
    /// </summary>
    /// <param name="split">The split of the surface; not <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="half">The half.</param>
    /// <returns>The corner.</returns>
    public static SectorEdge OffCorner(DiagonalSplit split, SplitHalf half)
    {
        SectorEdge named = split switch
        {
            DiagonalSplit.XnZp => SectorEdge.XnZp,
            DiagonalSplit.XpZp => SectorEdge.XpZp,
            DiagonalSplit.XpZn => SectorEdge.XpZn,
            DiagonalSplit.XnZn => SectorEdge.XnZn,
            _ => throw new ArgumentOutOfRangeException(nameof(split), split, "The surface has no diagonal split.")
        };

        return half == SplitHalf.Sloped ? named : (SectorEdge)(((int)named + 2) % 4);
    }

    /// <summary>
    /// Gets the corners whose heights shape a half: the flat half reads its own corner only, the sloped half every corner but the flat half's. An edit that moves none of them leaves
    /// the half where it is.
    /// </summary>
    /// <param name="split">The split of the surface; not <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="half">The half.</param>
    /// <returns>The corners.</returns>
    public static SectorCorners ReadCorners(DiagonalSplit split, SplitHalf half)
    {
        SectorCorners flat = OffCorner(split, SplitHalf.Flat).ToCorners();
        return half == SplitHalf.Flat ? flat : SectorCorners.All & ~flat;
    }

    /// <summary>
    /// Gets the half that a horizontal face of a split surface is. The first face (<see cref="SectorFace.Floor"/>, <see cref="SectorFace.Ceiling"/>) is the flat half of the splits
    /// <see cref="DiagonalSplit.XpZn"/> and <see cref="DiagonalSplit.XnZn"/> and the sloped half of the other two.
    /// </summary>
    /// <param name="split">The split of the face's surface; not <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="face">A floor or ceiling face.</param>
    /// <returns>The half.</returns>
    public static SplitHalf Of(DiagonalSplit split, SectorFace face)
    {
        bool firstFace = face is SectorFace.Floor or SectorFace.Ceiling;
        bool firstIsFlat = split is DiagonalSplit.XpZn or DiagonalSplit.XnZn;
        return firstFace == firstIsFlat ? SplitHalf.Flat : SplitHalf.Sloped;
    }
}
