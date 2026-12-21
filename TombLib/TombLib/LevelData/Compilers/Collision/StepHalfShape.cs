#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>
/// The shape of the step half of a diagonally split surface as the compilers read it: the apex and the step half's heights at the two diagonal corners
/// (<see cref="SectorSurface.GetHeight(SectorEdge, SurfaceHalf)"/>), which are the apex while the step half is not detached. Heights are in the unit of
/// the surface they are read from.
/// </summary>
internal static class StepHalfShape
{
    /// <summary>
    /// Gets whether the step half has heights of its own: it is detached and not flat at the height of its apex. A step half detached at the height of its
    /// apex is the flat step and compiles as one.
    /// </summary>
    /// <param name="surface">The surface.</param>
    public static bool HasOwnHeights(SectorSurface surface)
    {
        if (!surface.StepHalfDetached)
            return false;

        int apex = surface.GetHeight(surface.DiagonalSplit.GetApex());
        (int atLowXEnd, int atHighXEnd) = surface.GetStepDiagonal();

        return atLowXEnd != apex || atHighXEnd != apex;
    }

    /// <summary>Gets how much higher the step half is than the main half at the two corners on the diagonal.</summary>
    /// <param name="surface">The surface; its <see cref="SectorSurface.DiagonalSplit"/> is not <see cref="DiagonalSplit.None"/>.</param>
    /// <returns>The rise at the diagonal corner with the lower X and at the one with the higher X.</returns>
    /// <exception cref="InvalidOperationException">The surface has no diagonal split.</exception>
    public static (int AtLowXEnd, int AtHighXEnd) RiseOverMainHalf(SectorSurface surface)
    {
        (int stepAtLowXEnd, int stepAtHighXEnd) = surface.GetStepDiagonal();
        (SectorEdge lowXEnd, SectorEdge highXEnd) = surface.DiagonalSplit.GetDiagonalCorners();

        return (stepAtLowXEnd - surface.GetHeight(lowXEnd), stepAtHighXEnd - surface.GetHeight(highXEnd));
    }

    /// <summary>
    /// Gets the plane of the step half over the sector grid: its height at the corner of the sector with the lower X and the lower Z, and how much it rises
    /// over one sector along X and along Z. The plane holds the three corners of the step half exactly, and is level while the step half is flat.
    /// </summary>
    /// <param name="surface">The surface; its <see cref="SectorSurface.DiagonalSplit"/> is not <see cref="DiagonalSplit.None"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The surface has no diagonal split.</exception>
    public static (int HeightAtXnZn, int RiseAlongX, int RiseAlongZ) Plane(SectorSurface surface)
    {
        SectorEdge apex = surface.DiagonalSplit.GetApex();
        bool apexOnPositiveX = apex is SectorEdge.XpZp or SectorEdge.XpZn;
        bool apexOnPositiveZ = apex is SectorEdge.XnZp or SectorEdge.XpZp;

        // The two other corners of the step half lie on the diagonal: one across the sector from the apex along X, the other along Z.
        int apexHeight = surface.GetHeight(apex);
        int acrossX = surface.GetHeight(Corner(!apexOnPositiveX, apexOnPositiveZ), SurfaceHalf.Step);
        int acrossZ = surface.GetHeight(Corner(apexOnPositiveX, !apexOnPositiveZ), SurfaceHalf.Step);
        int riseAlongX = apexOnPositiveX ? apexHeight - acrossX : acrossX - apexHeight;
        int riseAlongZ = apexOnPositiveZ ? apexHeight - acrossZ : acrossZ - apexHeight;
        int heightAtXnZn = apexHeight - (apexOnPositiveX ? riseAlongX : 0) - (apexOnPositiveZ ? riseAlongZ : 0);

        return (heightAtXnZn, riseAlongX, riseAlongZ);
    }

    private static SectorEdge Corner(bool positiveX, bool positiveZ) => (positiveX, positiveZ) switch
    {
        (false, true) => SectorEdge.XnZp,
        (true, true) => SectorEdge.XpZp,
        (true, false) => SectorEdge.XpZn,
        _ => SectorEdge.XnZn
    };
}
