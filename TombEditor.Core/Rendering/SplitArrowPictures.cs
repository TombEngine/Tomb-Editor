using TombEditor.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Rendering;

/// <summary>
/// Chooses the selection arrow that one half of a split floor or ceiling shows. The picture comes from the corners that the edit moves (<see cref="SectorArrowEdit.MovedCorners"/>)
/// among the corners that shape the half, so the half shows what the keys do to it:
/// <list type="bullet">
/// <item>none of them: the cross, the arrow has no effect on the half;</item>
/// <item>all of them: no picture, the whole half moves, as with the whole face;</item>
/// <item>one corner: the corner arrow toward it;</item>
/// <item>two corners: the arrow toward the side they share, or the double arrow along the diagonal they span.</item>
/// </list>
/// The whole face shows no picture on either half: the keys move one half and the key for the other diagonal half moves the other.
/// </summary>
public static class SplitArrowPictures
{
    /// <summary>Gets the picture for one half.</summary>
    /// <param name="arrow">The arrow of the selection.</param>
    /// <param name="split">The diagonal split of the surface; not <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="half">The half.</param>
    /// <param name="isWall">Whether the sector is a diagonal wall.</param>
    /// <returns>The picture, in the orientation of the sector (north up); <see cref="SectorTexture.None"/> for the plain selection colour.</returns>
    public static SectorTexture Get(ArrowType arrow, DiagonalSplit split, SurfaceHalf half, bool isWall)
    {
        if (arrow == ArrowType.EntireFace)
            return SectorTexture.None;

        SectorCorners shaping = SplitHalves.ReadCorners(split, half);
        SectorCorners moved = SectorArrowEdit.MovedCorners(arrow, split, isWall) & shaping;

        if (moved == SectorCorners.None)
            return SectorTexture.cross;

        if (moved == shaping)
            return SectorTexture.None;

        return moved switch
        {
            SectorCorners.XnZp => SectorTexture.arrow_nw,
            SectorCorners.XpZp => SectorTexture.arrow_ne,
            SectorCorners.XpZn => SectorTexture.arrow_se,
            SectorCorners.XnZn => SectorTexture.arrow_sw,
            SectorCorners.XnZp | SectorCorners.XpZp => SectorTexture.arrow_up,
            SectorCorners.XpZp | SectorCorners.XpZn => SectorTexture.arrow_right,
            SectorCorners.XpZn | SectorCorners.XnZn => SectorTexture.arrow_down,
            SectorCorners.XnZn | SectorCorners.XnZp => SectorTexture.arrow_left,
            SectorCorners.XnZp | SectorCorners.XpZn => SectorTexture.arrow_nw_se,
            _ => SectorTexture.arrow_sw_ne
        };
    }
}
