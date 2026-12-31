#nullable enable

namespace TombLib.Rendering;

/// <summary>
/// The arrow of a selection of sectors: the part of each selected floor or ceiling that the raise and lower keys move. North is the positive Z, east the positive X.
/// </summary>
public enum ArrowType
{
    /// <summary>The whole face.</summary>
    EntireFace,

    /// <summary>The north edge: the corners XnZp and XpZp.</summary>
    EdgeN,

    /// <summary>The east edge: the corners XpZp and XpZn.</summary>
    EdgeE,

    /// <summary>The south edge: the corners XpZn and XnZn.</summary>
    EdgeS,

    /// <summary>The west edge: the corners XnZn and XnZp.</summary>
    EdgeW,

    /// <summary>The north-west corner, XnZp.</summary>
    CornerNW,

    /// <summary>The north-east corner, XpZp.</summary>
    CornerNE,

    /// <summary>The south-east corner, XpZn.</summary>
    CornerSE,

    /// <summary>The south-west corner, XnZn.</summary>
    CornerSW,

    /// <summary>
    /// The diagonal from the north-west to the south-east corner: the corners XnZp and XpZn. On a diagonal half whose diagonal it is, it is the edge of the half along the diagonal,
    /// and moving it tilts the half across the diagonal.
    /// </summary>
    DiagonalNWSE,

    /// <summary>
    /// The diagonal from the north-east to the south-west corner: the corners XpZp and XnZn. On a diagonal half whose diagonal it is, it is the edge of the half along the diagonal,
    /// and moving it tilts the half across the diagonal.
    /// </summary>
    DiagonalNESW
}
