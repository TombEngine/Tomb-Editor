#nullable enable

using System;

namespace TombLib.LevelData.SectorEnums.Extensions;

/// <summary>
/// The corners of the two triangles of a diagonally split surface. The split is named after the corner of its main half; the opposite corner is the
/// apex of the step half, and the other two corners lie on the diagonal that both halves share.
/// </summary>
public static class DiagonalSplitExtensions
{
    /// <summary>Gets the corner that only the main half has: the corner the split is named after.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="split"/> is <see cref="DiagonalSplit.None"/> or not a defined split.</exception>
    public static SectorEdge GetMainCorner(this DiagonalSplit split) => split switch
    {
        DiagonalSplit.XnZp => SectorEdge.XnZp,
        DiagonalSplit.XpZp => SectorEdge.XpZp,
        DiagonalSplit.XpZn => SectorEdge.XpZn,
        DiagonalSplit.XnZn => SectorEdge.XnZn,
        _ => throw new ArgumentOutOfRangeException(nameof(split), split, "The surface has no diagonal split.")
    };

    /// <summary>Gets the apex: the corner that only the step half has, opposite the corner the split is named after.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="split"/> is <see cref="DiagonalSplit.None"/> or not a defined split.</exception>
    public static SectorEdge GetApex(this DiagonalSplit split) => split switch
    {
        DiagonalSplit.XnZp => SectorEdge.XpZn,
        DiagonalSplit.XpZp => SectorEdge.XnZn,
        DiagonalSplit.XpZn => SectorEdge.XnZp,
        DiagonalSplit.XnZn => SectorEdge.XpZp,
        _ => throw new ArgumentOutOfRangeException(nameof(split), split, "The surface has no diagonal split.")
    };

    /// <summary>Gets the two corners on the diagonal that both halves share, the corner with the lower X first.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="split"/> is <see cref="DiagonalSplit.None"/> or not a defined split.</exception>
    public static (SectorEdge AtLowXEnd, SectorEdge AtHighXEnd) GetDiagonalCorners(this DiagonalSplit split) => split switch
    {
        DiagonalSplit.XpZn or DiagonalSplit.XnZp => (SectorEdge.XnZn, SectorEdge.XpZp),
        DiagonalSplit.XpZp or DiagonalSplit.XnZn => (SectorEdge.XnZp, SectorEdge.XpZn),
        _ => throw new ArgumentOutOfRangeException(nameof(split), split, "The surface has no diagonal split.")
    };

    /// <summary>Gets whether a corner lies on the diagonal of a split, so that both halves have it.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="split"/> is <see cref="DiagonalSplit.None"/> or not a defined split.</exception>
    public static bool IsDiagonalCorner(this DiagonalSplit split, SectorEdge corner)
    {
        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
        return corner == atLowXEnd || corner == atHighXEnd;
    }

    /// <summary>Gets the split along the same diagonal whose main half is the step half of <paramref name="split"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="split"/> is <see cref="DiagonalSplit.None"/> or not a defined split.</exception>
    public static DiagonalSplit GetOpposite(this DiagonalSplit split) => split switch
    {
        DiagonalSplit.XnZp => DiagonalSplit.XpZn,
        DiagonalSplit.XpZp => DiagonalSplit.XnZn,
        DiagonalSplit.XpZn => DiagonalSplit.XnZp,
        DiagonalSplit.XnZn => DiagonalSplit.XpZp,
        _ => throw new ArgumentOutOfRangeException(nameof(split), split, "The surface has no diagonal split.")
    };
}
