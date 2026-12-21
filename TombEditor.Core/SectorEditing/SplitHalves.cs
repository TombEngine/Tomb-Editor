using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.SectorEditing;

/// <summary>Which stored corners shape the halves of a split floor or ceiling, for the edits that move those corners.</summary>
public static class SplitHalves
{
    /// <summary>
    /// Gets the stored corners whose heights shape a half: the step half reads the apex only (its heights at the diagonal corners are the apex, or its own
    /// while it is detached, see <see cref="TombLib.LevelData.SectorStructs.SectorSurface.StepHalfDetached"/>), the main half every corner but the apex. An
    /// edit that moves none of them leaves the half where it is.
    /// </summary>
    /// <param name="split">The split of the surface; not <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="half">The half.</param>
    /// <returns>The corners.</returns>
    public static SectorCorners ReadCorners(DiagonalSplit split, SurfaceHalf half)
    {
        SectorCorners apex = split.GetApex().ToCorners();
        return half == SurfaceHalf.Step ? apex : SectorCorners.All & ~apex;
    }
}
