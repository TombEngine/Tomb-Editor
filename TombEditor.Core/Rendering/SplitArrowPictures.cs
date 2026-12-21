using TombEditor.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering;

namespace TombEditor.Rendering;

/// <summary>
/// Chooses the selection arrow that one half of a split floor or ceiling shows. The picture comes from the corners of the half that the edit moves
/// (<see cref="SectorArrowEdit.MovedCorners"/>), so the half shows what its keys do to it: the main half what the raise keys do, the step half what the keys for the other diagonal
/// half do, and a selected half what the raise keys do to it.
/// <list type="bullet">
/// <item>none of its corners: the cross, the arrow has no effect on the half;</item>
/// <item>all three: no picture, the whole half moves, as with the whole face;</item>
/// <item>one corner: the corner arrow toward it;</item>
/// <item>the two corners of a side: the arrow toward that side;</item>
/// <item>the two diagonal corners: the arrow from the half's own corner toward the diagonal, which tilts the half across it.</item>
/// </list>
/// </summary>
public static class SplitArrowPictures
{
    /// <summary>Gets the picture for one half.</summary>
    /// <param name="arrow">The arrow of the selection.</param>
    /// <param name="split">The diagonal split of the surface; not <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="half">The half.</param>
    /// <returns>The picture, in the orientation of the sector (north up); <see cref="SectorTexture.None"/> for the plain selection colour.</returns>
    public static SectorTexture Get(ArrowType arrow, DiagonalSplit split, SurfaceHalf half)
    {
        SectorCorners corners = SplitHalves.Corners(split, half);
        SectorCorners moved = SectorArrowEdit.MovedCorners(arrow, split, half);

        if (moved == SectorCorners.None)
            return SectorTexture.cross;

        if (moved == corners)
            return SectorTexture.None;

        // The diagonal corners are the corners of the half other than its own; the arrow toward them points at the corner opposite its own, which the picture fit puts in the middle of
        // the diagonal.
        if (moved == (corners & ~split.GetOwnCorner(half).ToCorners()))
            moved = SectorCorners.All & ~corners;

        return moved switch
        {
            SectorCorners.XnZp => SectorTexture.arrow_nw,
            SectorCorners.XpZp => SectorTexture.arrow_ne,
            SectorCorners.XpZn => SectorTexture.arrow_se,
            SectorCorners.XnZn => SectorTexture.arrow_sw,
            SectorCorners.XnZp | SectorCorners.XpZp => SectorTexture.arrow_up,
            SectorCorners.XpZp | SectorCorners.XpZn => SectorTexture.arrow_right,
            SectorCorners.XpZn | SectorCorners.XnZn => SectorTexture.arrow_down,
            _ => SectorTexture.arrow_left
        };
    }
}
