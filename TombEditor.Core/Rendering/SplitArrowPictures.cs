using System;
using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering;

namespace TombEditor.Rendering;

/// <summary>
/// Chooses the selection arrow that one half of a split floor or ceiling shows, and where the unstretched fit puts it. The picture comes from the corners of the half that the edit
/// moves (<see cref="SectorArrowEdit.MovedCorners"/>), so the half shows what its keys do to it: the main half what the raise keys do, the step half what the keys for the other
/// diagonal half do, and a selected half what the raise keys do to it.
/// <list type="bullet">
/// <item>none of its corners: the cross, the arrow has no effect on the half, as on the main half of a step that keeps its shape in a larger selection;</item>
/// <item>all three: no picture, the whole half moves, as with the whole face;</item>
/// <item>one corner: the corner arrow toward it;</item>
/// <item>the two corners of a side: the arrow toward that side;</item>
/// <item>the two diagonal corners: the arrow from the half's own corner toward the diagonal, which tilts the half across it.</item>
/// </list>
/// </summary>
public static class SplitArrowPictures
{
    /// <summary>The side of the square that the unstretched fit draws a picture in, as a part of the sector's side.</summary>
    public const float SquareSize = 0.4f;

    /// <summary>The part of a picture's side, along each of its four sides, in which the arrow and cross pictures draw nothing.</summary>
    public const float PictureMargin = 36.0f / 256.0f;

    // What the arrow moves in a half, from the half's own corner at the right angle; the two diagonal corners are the others.
    private enum Move
    {
        Nothing,
        Whole,
        OwnCorner,
        DiagonalCorner,
        Side,
        Diagonal
    }

    /// <summary>Gets the picture for one half.</summary>
    /// <param name="arrow">The arrow of the selection.</param>
    /// <param name="split">The diagonal split of the surface; not <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="half">The half.</param>
    /// <param name="keepsStep">Whether the half belongs to a diagonal step of a region that keeps its steps (<see cref="SectorArrowEdit.KeepsSteps"/>).</param>
    /// <returns>The picture, in the orientation of the sector (north up); <see cref="SectorTexture.None"/> for the plain selection colour.</returns>
    public static SectorTexture Get(ArrowType arrow, DiagonalSplit split, SurfaceHalf half, bool keepsStep = false)
    {
        (Move move, SectorCorners moved) = Read(arrow, split, half, keepsStep);

        // The arrow across the diagonal points at the corner opposite the half's own corner, which the triangle fit puts in the middle of the diagonal.
        SectorCorners pointedAt = move == Move.Diagonal ? SectorCorners.All & ~SplitHalves.Corners(split, half) : moved;

        return move switch
        {
            Move.Nothing => SectorTexture.cross,
            Move.Whole => SectorTexture.None,
            _ => pointedAt switch
            {
                SectorCorners.XnZp => SectorTexture.arrow_nw,
                SectorCorners.XpZp => SectorTexture.arrow_ne,
                SectorCorners.XpZn => SectorTexture.arrow_se,
                SectorCorners.XnZn => SectorTexture.arrow_sw,
                SectorCorners.XnZp | SectorCorners.XpZp => SectorTexture.arrow_up,
                SectorCorners.XpZp | SectorCorners.XpZn => SectorTexture.arrow_right,
                SectorCorners.XpZn | SectorCorners.XnZn => SectorTexture.arrow_down,
                _ => SectorTexture.arrow_left
            }
        };
    }

    /// <summary>
    /// Gets the square in which the unstretched fit draws the picture of one half: <see cref="SquareSize"/> wide, unrotated, and placed where the picture marks what moves.
    /// <list type="bullet">
    /// <item>the half's own corner: in that corner, from where the geometry view draws the corner's marker (<see cref="HalfMarkers.Inset"/>), so the arrow points at the marker and
    /// its margin keeps the drawing clear of it;</item>
    /// <item>one diagonal corner: along the side from the half's own corner to it, as near to it as the picture fits in the half (<see cref="PictureMargin"/>);</item>
    /// <item>the two corners of a side: in the middle of that side;</item>
    /// <item>the two diagonal corners: with its far corner at the middle of the diagonal, so the arrow points at the middle of the edge it tilts;</item>
    /// <item>nothing (the cross) and the whole half (no picture): in the middle of the half.</item>
    /// </list>
    /// Every place keeps the drawing inside the half, so the picture is never cut at the diagonal.
    /// </summary>
    /// <param name="arrow">The arrow of the selection.</param>
    /// <param name="split">The diagonal split of the surface; not <see cref="DiagonalSplit.None"/>.</param>
    /// <param name="half">The half.</param>
    /// <param name="keepsStep">Whether the half belongs to a diagonal step of a region that keeps its steps (<see cref="SectorArrowEdit.KeepsSteps"/>).</param>
    /// <returns>The square in the sector, X east and Y south, from 0 to 1, as the pictures are laid out.</returns>
    public static Rectangle2 GetSquare(ArrowType arrow, DiagonalSplit split, SurfaceHalf half, bool keepsStep = false)
    {
        (Move move, SectorCorners moved) = Read(arrow, split, half, keepsStep);
        SectorEdge ownCorner = split.GetOwnCorner(half);

        // The place along the side toward the moved diagonal corner, from the half's own corner.
        float alongSide = move switch
        {
            Move.DiagonalCorner => 1.0f - 2.0f * SquareSize * (1.0f - PictureMargin),
            Move.Side => (1.0f - SquareSize) / 2.0f,
            _ => 0.0f
        };

        // The low corner of the square, measured from the half's own corner along its two sides.
        Vector2 fromOwnCorner = move switch
        {
            Move.OwnCorner => new Vector2(HalfMarkers.Inset),
            Move.Diagonal => new Vector2(0.5f - SquareSize),
            Move.DiagonalCorner or Move.Side => AlongSideTo(ownCorner, moved & ~ownCorner.ToCorners(), alongSide),
            // The middle of the half, a third of the way along both of its sides.
            _ => new Vector2(1.0f / 3.0f - SquareSize / 2.0f)
        };

        Vector2 corner = CornerPosition(ownCorner);
        Vector2 start = Vector2.Lerp(fromOwnCorner, Vector2.One - fromOwnCorner - new Vector2(SquareSize), corner);
        return new Rectangle2(start, start + new Vector2(SquareSize));
    }

    private static (Move Move, SectorCorners Moved) Read(ArrowType arrow, DiagonalSplit split, SurfaceHalf half, bool keepsStep)
    {
        SectorCorners corners = SplitHalves.Corners(split, half);
        SectorCorners moved = keepsStep && half == SurfaceHalf.Main ? SectorArrowEdit.MovedCornersOfKeptStep(arrow, split) : SectorArrowEdit.MovedCorners(arrow, split, half);
        SectorCorners ownCorner = split.GetOwnCorner(half).ToCorners();

        Move move = moved switch
        {
            SectorCorners.None => Move.Nothing,
            _ when moved == corners => Move.Whole,
            _ when moved == ownCorner => Move.OwnCorner,
            _ when moved == (corners & ~ownCorner) => Move.Diagonal,
            _ when (moved & ownCorner) != 0 => Move.Side,
            _ => Move.DiagonalCorner
        };

        return (move, moved);
    }

    // The offset along the side from a corner to a corner next to it.
    private static Vector2 AlongSideTo(SectorEdge from, SectorCorners to, float distance)
    {
        Vector2 toPosition = to switch
        {
            SectorCorners.XnZp => CornerPosition(SectorEdge.XnZp),
            SectorCorners.XpZp => CornerPosition(SectorEdge.XpZp),
            SectorCorners.XpZn => CornerPosition(SectorEdge.XpZn),
            SectorCorners.XnZn => CornerPosition(SectorEdge.XnZn),
            _ => throw new ArgumentOutOfRangeException(nameof(to), to, "Not one corner.")
        };

        return Vector2.Abs(toPosition - CornerPosition(from)) * distance;
    }

    /// <summary>The place of a corner in the sector, X east and Y south, from 0 to 1, as the pictures and their squares are laid out.</summary>
    internal static Vector2 CornerPosition(SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => new Vector2(0.0f, 0.0f),
        SectorEdge.XpZp => new Vector2(1.0f, 0.0f),
        SectorEdge.XpZn => new Vector2(1.0f, 1.0f),
        _ => new Vector2(0.0f, 1.0f)
    };
}
