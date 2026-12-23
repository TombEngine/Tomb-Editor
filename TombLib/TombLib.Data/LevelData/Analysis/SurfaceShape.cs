#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// The floor or the ceiling of a sector as the level geometry and the collision of the compiled level have it: two triangles cut along one diagonal, or,
/// for a diagonal step or wall, the main half at the named corner and the step half at the opposite corner (the apex). The step half is flat at the height
/// of the apex, unless it is detached and has heights of its own at the two diagonal corners.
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
/// <param name="StepHalf">
/// The heights of a detached step half at the two diagonal corners, or <see langword="null"/> when the step half is flat at the apex. It counts only with a
/// diagonal split.
/// </param>
public readonly record struct SurfaceShape(int XnZp, int XpZp, int XpZn, int XnZn, DiagonalSplit DiagonalSplit, bool SplitXEqualsZ, StepHalfHeights? StepHalf = null)
{
    /// <summary>Gets the shape of a surface of a sector.</summary>
    /// <param name="surface">The floor or the ceiling.</param>
    /// <returns>The shape.</returns>
    public static SurfaceShape Of(SectorSurface surface)
        => new(surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn, surface.DiagonalSplit, surface.SplitDirectionIsXEqualsZWithDiagonalSplit, StepHalfHeights.Of(surface));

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

    /// <summary>Gets the lowest corner, the corners of a detached step half included.</summary>
    public int Min
    {
        get
        {
            int min = Math.Min(Math.Min(XnZp, XpZp), Math.Min(XpZn, XnZn));
            return DetachedStepHalf is { } step ? Math.Min(min, Math.Min(step.AtLowXEnd, step.AtHighXEnd)) : min;
        }
    }

    /// <summary>Gets the highest corner, the corners of a detached step half included.</summary>
    public int Max
    {
        get
        {
            int max = Math.Max(Math.Max(XnZp, XpZp), Math.Max(XpZn, XnZn));
            return DetachedStepHalf is { } step ? Math.Max(max, Math.Max(step.AtLowXEnd, step.AtHighXEnd)) : max;
        }
    }

    /// <summary>
    /// Gets whether the surface is steep enough for Lara to slide on: a triangle of it tilts by more than two clicks along X or along Z, the rule of
    /// <see cref="SectorSurface.IsSlide"/>. The step half of a diagonal step does not tilt unless it is detached; a detached step half is tested as a plane
    /// of its own, as <see cref="SectorSurface.HasSlope"/> does.
    /// </summary>
    public bool IsSteep
    {
        get
        {
            const int maxTilt = 2 * Level.FullClickHeight;

            if (SectorSurface.IsSlide(XnZp, XpZp, XpZn, XnZn, DiagonalSplit, SplitXEqualsZ, maxTilt))
                return true;

            if (DetachedStepHalf is null)
                return false;

            // The step half is the main half of the opposite split along the same diagonal.
            SurfaceShape step = StepTriangle();
            return SectorSurface.IsSlide(step.XnZp, step.XpZp, step.XpZn, step.XnZn, DiagonalSplit.GetOpposite(), SplitXEqualsZ, maxTilt);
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
    /// Gets the height of the apex, the corner that only the step half of a diagonal step or wall has: the height of the whole step half while it is not
    /// detached. On a diagonal wall the step half is the floor or the ceiling that is left beside the wall. A surface without a diagonal split gives the
    /// height of the corner of the lower X and Z.
    /// </summary>
    public int FlatPartHeight
        => DiagonalSplit == DiagonalSplit.None ? XnZn : HeightOf(DiagonalSplit.GetApex());

    /// <summary>
    /// Gets the lowest and the highest corner of the step half of a diagonal step or wall: its apex and, while it is detached, its own heights at the two
    /// diagonal corners. A surface without a diagonal split gives <see cref="FlatPartHeight"/> for both.
    /// </summary>
    public (int Lowest, int Highest) StepHalfRange
    {
        get
        {
            int apex = FlatPartHeight;

            if (DetachedStepHalf is not { } step)
                return (apex, apex);

            return (Math.Min(apex, Math.Min(step.AtLowXEnd, step.AtHighXEnd)), Math.Max(apex, Math.Max(step.AtLowXEnd, step.AtHighXEnd)));
        }
    }

    /// <summary>
    /// Gets the height of the surface at a point of the sector: on the plane of the triangle that holds the point. The step half of a diagonal step is the
    /// plane through its apex and its heights at the two diagonal corners, which is flat at the apex (<see cref="FlatPartHeight"/>) while it is not detached.
    /// </summary>
    /// <remarks>
    /// The diagonal of a diagonal step is a vertical face between the main half and the step half, so a point exactly on it has two heights. By default it is
    /// read on the triangle that <see cref="IsOnSideOf"/> gives it, the triangle of the higher Z (<c>v &gt;= u</c>) or of the higher X and Z
    /// (<c>u + v &gt;= 1</c>): that is the main half at the corners of the higher Z and the step half at the other two. With
    /// <paramref name="diagonalOnMainHalf"/> it is read on the main half at every corner.
    /// </remarks>
    /// <param name="u">The fraction on X, 0 to 1.</param>
    /// <param name="v">The fraction on Z, 0 to 1.</param>
    /// <param name="diagonalOnMainHalf">Whether a point on the diagonal of a diagonal step or wall is read on the main half, whichever corner it is at.</param>
    /// <returns>The height.</returns>
    public float HeightAt(float u, float v, bool diagonalOnMainHalf = false)
    {
        if (DiagonalSplit != DiagonalSplit.None)
        {
            SectorEdge corner = DiagonalSplit.GetMainCorner();
            bool isOnDiagonal = corner is SectorEdge.XnZp or SectorEdge.XpZn ? v == u : u + v == 1.0f;

            // The step half is the triangle on the other side of the same diagonal, so the plane below picks its three corners for a point in it.
            if (!IsOnSideOf(corner, u, v) && !(diagonalOnMainHalf && isOnDiagonal))
                return DetachedStepHalf is null ? FlatPartHeight : StepTriangle().PlaneAt(u, v);
        }

        return PlaneAt(u, v);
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

    // The step half while it is detached; it counts only with a diagonal split.
    private StepHalfHeights? DetachedStepHalf
        => DiagonalSplit == DiagonalSplit.None ? null : StepHalf;

    // The heights of the triangle that holds the point, for the diagonal of the surface.
    private float PlaneAt(float u, float v)
    {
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

    // The surface with the step half's own heights at the two diagonal corners: its triangle on the side of the apex is the step half.
    private SurfaceShape StepTriangle()
    {
        if (DetachedStepHalf is not { } step)
            return this;

        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = DiagonalSplit.GetDiagonalCorners();
        return WithCorner(atLowXEnd, step.AtLowXEnd).WithCorner(atHighXEnd, step.AtHighXEnd);
    }

    private SurfaceShape WithCorner(SectorEdge corner, int height) => corner switch
    {
        SectorEdge.XnZp => this with { XnZp = height },
        SectorEdge.XpZp => this with { XpZp = height },
        SectorEdge.XpZn => this with { XpZn = height },
        _ => this with { XnZn = height }
    };

    // A ghost block offsets each corner; a corner on the diagonal is offset in both halves, as the compilers do.
    private static SurfaceShape WithGhost(SurfaceShape shape, SectorSurface? ghost)
    {
        if (ghost is not { } offsets)
            return shape;

        StepHalfHeights? stepHalf = shape.StepHalf;

        if (shape.DetachedStepHalf is { } step)
        {
            (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = shape.DiagonalSplit.GetDiagonalCorners();
            stepHalf = new StepHalfHeights(step.AtLowXEnd + offsets.GetHeight(atLowXEnd), step.AtHighXEnd + offsets.GetHeight(atHighXEnd));
        }

        return shape with
        {
            XnZp = shape.XnZp + offsets.XnZp,
            XpZp = shape.XpZp + offsets.XpZp,
            XpZn = shape.XpZn + offsets.XpZn,
            XnZn = shape.XnZn + offsets.XnZn,
            StepHalf = stepHalf
        };
    }
}
