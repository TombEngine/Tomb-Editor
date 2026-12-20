#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// The floor or the ceiling of a sector as the level geometry and the collision of the compiled level have it: two triangles cut along one diagonal, or,
/// for a diagonal step or wall, a sloped triangle at the named corner and a flat triangle at the height of the opposite corner.
/// </summary>
/// <remarks>
/// A point in a sector is given by its fractions: <c>u</c> runs from the side of the lower X (0) to the side of the higher X (1), and <c>v</c> likewise on Z.
/// Heights are world units relative to the room, Y up.
/// </remarks>
/// <param name="XnZp">The height of the corner of the lower X and the higher Z.</param>
/// <param name="XpZp">The height of the corner of the higher X and the higher Z.</param>
/// <param name="XpZn">The height of the corner of the higher X and the lower Z.</param>
/// <param name="XnZn">The height of the corner of the lower X and the lower Z.</param>
/// <param name="DiagonalSplit">The corner of a diagonal step or wall, or <see cref="DiagonalSplit.None"/>.</param>
/// <param name="SplitXEqualsZ">Whether the diagonal runs from the corner of the lower X and Z to the corner of the higher X and Z.</param>
public readonly record struct SurfaceShape(int XnZp, int XpZp, int XpZn, int XnZn, DiagonalSplit DiagonalSplit, bool SplitXEqualsZ)
{
    /// <summary>Gets the shape of a surface of a sector.</summary>
    /// <param name="surface">The floor or the ceiling.</param>
    /// <returns>The shape.</returns>
    public static SurfaceShape Of(SectorSurface surface)
        => new(surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn, surface.DiagonalSplit, surface.SplitDirectionIsXEqualsZWithDiagonalSplit);

    /// <summary>
    /// Gets the floor of a sector that Lara collides with: the floor with the offsets of a ghost block added, the way the level compiler writes it. The
    /// diagonal stays the one of the floor.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <returns>The floor.</returns>
    public static SurfaceShape CollisionFloor(Sector sector)
        => WithGhost(Of(sector.Floor), sector.HasGhostBlock && sector.GhostBlock.Valid ? sector.GhostBlock.Floor : null);

    /// <summary>Gets the ceiling of a sector that Lara collides with, like <see cref="CollisionFloor"/>.</summary>
    /// <param name="sector">The sector.</param>
    /// <returns>The ceiling.</returns>
    public static SurfaceShape CollisionCeiling(Sector sector)
        => WithGhost(Of(sector.Ceiling), sector.HasGhostBlock && sector.GhostBlock.Valid ? sector.GhostBlock.Ceiling : null);

    /// <summary>Gets the lowest corner.</summary>
    public int Min
        => Math.Min(Math.Min(XnZp, XpZp), Math.Min(XpZn, XnZn));

    /// <summary>Gets the highest corner.</summary>
    public int Max
        => Math.Max(Math.Max(XnZp, XpZp), Math.Max(XpZn, XnZn));

    /// <summary>
    /// Gets whether the surface is steep enough for Lara to slide on: it rises more than two clicks across the sector (or across the sloped triangle of a
    /// diagonal step), the rule of <see cref="SectorSurface.HasSlope"/>.
    /// </summary>
    public bool IsSteep
    {
        get
        {
            const int steepRise = 2 * Level.FullClickHeight;

            if (DiagonalSplit == DiagonalSplit.None)
                return Max - Min > steepRise;

            SectorEdge corner = CornerOf(DiagonalSplit);
            (SectorEdge first, SectorEdge second) = corner is SectorEdge.XnZp or SectorEdge.XpZn ? (SectorEdge.XnZn, SectorEdge.XpZp) : (SectorEdge.XnZp, SectorEdge.XpZn);

            return Math.Abs(HeightOf(corner) - Math.Min(HeightOf(first), HeightOf(second))) > steepRise;
        }
    }

    /// <summary>Gets the height of a corner.</summary>
    /// <param name="corner">The corner.</param>
    /// <returns>The height.</returns>
    public int HeightOf(SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => XnZp,
        SectorEdge.XpZp => XpZp,
        SectorEdge.XpZn => XpZn,
        SectorEdge.XnZn => XnZn,
        _ => throw new ArgumentOutOfRangeException(nameof(corner), corner, "A sector has four corners.")
    };

    /// <summary>
    /// Gets the height of the flat triangle of a diagonal step or wall: the height of the corner opposite the named one. On a diagonal wall it is the floor or the ceiling
    /// that is left beside the wall. A surface without a diagonal split gives the height of the corner of the lower X and Z.
    /// </summary>
    public int FlatPartHeight
        => DiagonalSplit == DiagonalSplit.None ? XnZn : HeightOf(Opposite(CornerOf(DiagonalSplit)));

    /// <summary>
    /// Gets the height of the surface at a point of the sector: on the plane of the triangle that holds the point. The flat triangle of a diagonal step has
    /// the height of the corner opposite the step (<see cref="FlatPartHeight"/>).
    /// </summary>
    /// <remarks>
    /// The diagonal of a diagonal step is a vertical face between the step and the flat triangle, so a point exactly on it has two heights. By default it is read on the
    /// triangle that <see cref="IsOnSideOf"/> gives it, the triangle of the higher Z (<c>v &gt;= u</c>) or of the higher X and Z (<c>u + v &gt;= 1</c>): that is the step
    /// at the corners of the higher Z and the flat triangle at the other two. With <paramref name="diagonalOnStep"/> it is read on the step at every corner.
    /// </remarks>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <param name="diagonalOnStep">Whether a point on the diagonal of a diagonal step or wall is read on the step, whichever corner it is at.</param>
    /// <returns>The height.</returns>
    public float HeightAt(float u, float v, bool diagonalOnStep = false)
    {
        if (DiagonalSplit != DiagonalSplit.None)
        {
            SectorEdge corner = CornerOf(DiagonalSplit);
            bool isOnDiagonal = corner is SectorEdge.XnZp or SectorEdge.XpZn ? v == u : u + v == 1.0f;

            // The two planes below meet on the diagonal of the split, so a point on it gets the height of the step from either.
            if (!IsOnSideOf(corner, u, v) && !(diagonalOnStep && isOnDiagonal))
                return FlatPartHeight;
        }

        if (SplitXEqualsZ)
        {
            // The triangles hold the corner of the lower X and higher Z (v >= u) and the corner of the higher X and lower Z.
            return v >= u
                ? XnZn + v * (XnZp - XnZn) + u * (XpZp - XnZp)
                : XnZn + u * (XpZn - XnZn) + v * (XpZp - XpZn);
        }

        // The triangles hold the corner of the higher X and Z (u + v >= 1) and the corner of the lower X and Z.
        return u + v >= 1.0f
            ? XpZp + (u - 1.0f) * (XpZp - XnZp) + (v - 1.0f) * (XpZp - XpZn)
            : XnZn + u * (XpZn - XnZn) + v * (XnZp - XnZn);
    }

    /// <summary>Gets whether a point lies in the triangle of the sector that holds a corner, for the diagonal that does not pass through that corner.</summary>
    /// <param name="corner">The corner.</param>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <returns><see langword="true"/> when the point is on the side of the corner.</returns>
    public static bool IsOnSideOf(SectorEdge corner, float u, float v) => corner switch
    {
        SectorEdge.XnZp => v >= u,
        SectorEdge.XpZn => v < u,
        SectorEdge.XpZp => u + v >= 1.0f,
        SectorEdge.XnZn => u + v < 1.0f,
        _ => throw new ArgumentOutOfRangeException(nameof(corner), corner, "A sector has four corners.")
    };

    /// <summary>Gets the corner of a diagonal split.</summary>
    /// <param name="split">The split, not <see cref="DiagonalSplit.None"/>.</param>
    /// <returns>The corner.</returns>
    public static SectorEdge CornerOf(DiagonalSplit split) => split switch
    {
        DiagonalSplit.XnZp => SectorEdge.XnZp,
        DiagonalSplit.XpZp => SectorEdge.XpZp,
        DiagonalSplit.XpZn => SectorEdge.XpZn,
        DiagonalSplit.XnZn => SectorEdge.XnZn,
        _ => throw new ArgumentOutOfRangeException(nameof(split), split, "Only a diagonal split has a corner.")
    };

    private static SectorEdge Opposite(SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => SectorEdge.XpZn,
        SectorEdge.XpZp => SectorEdge.XnZn,
        SectorEdge.XpZn => SectorEdge.XnZp,
        _ => SectorEdge.XpZp
    };

    private static SurfaceShape WithGhost(SurfaceShape shape, SectorSurface? ghost)
    {
        if (ghost is not { } offsets)
            return shape;

        return shape with
        {
            XnZp = shape.XnZp + offsets.XnZp,
            XpZp = shape.XpZp + offsets.XpZp,
            XpZn = shape.XpZn + offsets.XpZn,
            XnZn = shape.XnZn + offsets.XnZn
        };
    }
}
