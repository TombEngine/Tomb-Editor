using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.SectorEditing;

/// <summary>The corners of the halves of a split floor or ceiling, for the edits that move them.</summary>
public static class SplitHalves
{
    /// <summary>
    /// Gets the three corners of a half: its own corner at the right angle and the two diagonal corners. The halves share the diagonal corners as places, not as heights: the main
    /// half reads the stored corners there, the step half the apex or, while it is detached, its own heights (see
    /// <see cref="TombLib.LevelData.SectorStructs.SectorSurface.GetHeight(SectorEdge, SurfaceHalf)"/>).
    /// </summary>
    /// <param name="split">The split of the surface; not <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="half">The half.</param>
    /// <returns>The corners.</returns>
    public static SectorCorners Corners(DiagonalSplit split, SurfaceHalf half)
        => SectorCorners.All & ~split.GetOwnCorner(half == SurfaceHalf.Main ? SurfaceHalf.Step : SurfaceHalf.Main).ToCorners();
}
