using System;
using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// The heights of a floor, a ceiling or a split at the four corners of a sector.
/// </summary>
/// <remarks>
/// The heights are in units, seen from the height of the room: add the Y of <see cref="LevelRoom.Position"/> for the height in the level. A sector is 1024 units wide, and a click is 256 units. TombEngine takes every
/// height. For the other engines a build rounds the heights to whole clicks.
/// </remarks>
/// <param name="NorthWest">The height at the smaller X and the greater Z.</param>
/// <param name="NorthEast">The height at the greater X and the greater Z.</param>
/// <param name="SouthEast">The height at the greater X and the smaller Z.</param>
/// <param name="SouthWest">The height at the smaller X and the smaller Z.</param>
public readonly record struct CornerHeights(int NorthWest, int NorthEast, int SouthEast, int SouthWest)
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CornerHeights"/> struct with the same height at each corner.
    /// </summary>
    /// <param name="height">The height.</param>
    public CornerHeights(int height) : this(height, height, height, height)
    { }

    /// <summary>Gets the height of the highest corner.</summary>
    public int Highest => Math.Max(Math.Max(NorthWest, NorthEast), Math.Max(SouthEast, SouthWest));

    /// <summary>Gets the height of the lowest corner.</summary>
    public int Lowest => Math.Min(Math.Min(NorthWest, NorthEast), Math.Min(SouthEast, SouthWest));
}

/// <summary>
/// The heights that the lower or higher half of a diagonal step has at the two ends of the diagonal, in units as in <see cref="CornerHeights"/>.
/// </summary>
/// <param name="West">The height at the end with the smaller X.</param>
/// <param name="East">The height at the end with the greater X.</param>
public readonly record struct StepEnds(int West, int East);

/// <summary>
/// The line along which a surface that is not flat is folded into two triangles.
/// </summary>
public enum SurfaceFold
{
    /// <summary>The surface is one plane, or has a diagonal step.</summary>
    None,

    /// <summary>From the corner in the south-west to the one in the north-east.</summary>
    SouthWestToNorthEast,

    /// <summary>From the corner in the north-west to the one in the south-east.</summary>
    NorthWestToSouthEast
}

/// <summary>
/// The shape of the floor or the ceiling of a sector.
/// </summary>
public sealed record LevelSurface
{
    /// <summary>Gets the heights of the corners.</summary>
    public required CornerHeights Heights { get; init; }

    /// <summary>
    /// Gets the extra splits, which cut the walls of the sector into pieces with a texture of their own. Those of a floor go down from it, those of a ceiling up from it, the one next to the surface first.
    /// </summary>
    public IReadOnlyList<CornerHeights> Splits { get; init; } = [];

    /// <summary>Gets the line along which the surface is folded.</summary>
    public SurfaceFold Fold { get; init; }

    /// <summary>
    /// Gets the corner of the main half of a diagonal step, or <see cref="SectorCorner.None"/> for a surface without one. The main half has the heights of this corner and of the two beside it. The other half has the
    /// height of the corner across, and <see cref="Step"/> at the diagonal. In a diagonal wall the main half is the wall. A
    /// whole wall can have a corner that it does not show, after a paste by hand.
    /// </summary>
    public SectorCorner Diagonal { get; init; }

    /// <summary>Gets the heights of the other half of a diagonal step at the ends of the diagonal, or <see langword="null"/> for a surface without a step. In a flat half, both are the height of its corner.</summary>
    public StepEnds? Step { get; init; }
}

/// <summary>
/// The new shape of a floor or a ceiling. What is given is taken exactly or the edit is refused. What is <see langword="null"/> stays as it is, except that it makes way for what is given, as in the work by hand.
/// </summary>
public sealed record SurfaceChange
{
    /// <summary>Gets the heights of the corners. The floor cannot be above the ceiling; with a diagonal step, no corner of it can be above any corner of the ceiling.</summary>
    public CornerHeights? Heights { get; init; }

    /// <summary>
    /// Gets the extra splits, which replace all that the surface has, 8 at most (<see cref="LevelSurface.Splits"/>). None can be on the wrong side of the one before it. A saved level keeps only the splits that cut a wall
    /// towards a sector beside this one. It leaves out one below the lowest floor beside the sector, and also one that cuts nothing but the wall between the two halves of a diagonal step.
    /// </summary>
    public IReadOnlyList<CornerHeights>? Splits { get; init; }

    /// <summary>Gets the line to fold the surface along. A flat surface shows none, so there it changes nothing.</summary>
    public SurfaceFold? Fold { get; init; }

    /// <summary>
    /// Gets the corner of the main half of a diagonal step, or <see cref="SectorCorner.None"/> to take the step away. When the surface has no such step yet, the two corners beside this one get its height unless
    /// <see cref="Heights"/> tells other ones, and the other half is flat unless <see cref="Step"/> tells more. In a diagonal wall, the floor and the ceiling have the same corner.
    /// The ceiling of a new diagonal wall keeps its heights.
    /// </summary>
    /// <remarks>
    /// Heights that are not given make way in a surface with a new step: a floor goes down and a ceiling goes up as far as the other surface needs it, and so does the corner of a flat half that would be past the main half at
    /// both ends. A floor does not make way for a ceiling with new heights in the same edit, which is refused then.
    /// </remarks>
    public SectorCorner? Diagonal { get; init; }

    /// <summary>
    /// Gets the heights of the other half of a diagonal step at the ends of the diagonal. The two halves can cross, but the half cannot be past the main half at both ends: above it in a floor, below it in a ceiling. In
    /// a diagonal wall it cannot be past it at all, unless it is flat.
    /// </summary>
    /// <remarks>
    /// Without it, a half that nobody detached stays flat and follows its corner, and another one keeps its heights as far as the main half and the other surface let it.
    /// A floor that goes up past the second half of the ceiling is refused, so an edit that lifts both gives that half too.
    /// </remarks>
    public StepEnds? Step { get; init; }
}
