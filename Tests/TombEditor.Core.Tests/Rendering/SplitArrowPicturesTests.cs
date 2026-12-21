using System.Numerics;
using TombEditor.Rendering;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// The arrow that each half of a split sector shows, on a split at its north-west corner: the main half has the north-west corner, the step half the south-east one, and both have
/// the diagonal corners north-east and south-west. A cross marks a half that the arrow leaves alone, no picture a half that moves whole, and the diagonal edge of a half shows the
/// arrow from its own corner across the diagonal. The unstretched fit places each picture where it marks what moves, inside its half, on every split.
/// </summary>
[TestClass]
public sealed class SplitArrowPicturesTests
{
    private static readonly SectorEdge[] s_corners = [SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn];

    [TestMethod]
    [DataRow(ArrowType.EntireFace, SectorTexture.None, SectorTexture.None)]
    [DataRow(ArrowType.EdgeN, SectorTexture.arrow_up, SectorTexture.arrow_ne)]
    [DataRow(ArrowType.EdgeE, SectorTexture.arrow_ne, SectorTexture.arrow_right)]
    [DataRow(ArrowType.EdgeS, SectorTexture.arrow_sw, SectorTexture.arrow_down)]
    [DataRow(ArrowType.EdgeW, SectorTexture.arrow_left, SectorTexture.arrow_sw)]
    [DataRow(ArrowType.CornerNW, SectorTexture.arrow_nw, SectorTexture.cross)]
    [DataRow(ArrowType.CornerNE, SectorTexture.arrow_ne, SectorTexture.arrow_ne)]
    [DataRow(ArrowType.CornerSE, SectorTexture.cross, SectorTexture.arrow_se)]
    [DataRow(ArrowType.CornerSW, SectorTexture.arrow_sw, SectorTexture.arrow_sw)]
    [DataRow(ArrowType.DiagonalNWSE, SectorTexture.arrow_nw, SectorTexture.arrow_se)]
    [DataRow(ArrowType.DiagonalNESW, SectorTexture.arrow_se, SectorTexture.arrow_nw)]
    public void EachHalfShowsWhatTheArrowMovesInIt(ArrowType arrow, SectorTexture main, SectorTexture step)
    {
        Assert.AreEqual(main, SplitArrowPictures.Get(arrow, DiagonalSplit.XnZp, SurfaceHalf.Main));
        Assert.AreEqual(step, SplitArrowPictures.Get(arrow, DiagonalSplit.XnZp, SurfaceHalf.Step));
    }

    [TestMethod]
    public void EveryPlacedPictureDrawsInsideItsHalf()
    {
        foreach ((ArrowType arrow, DiagonalSplit split, SurfaceHalf half) in PicturedHalves())
        {
            Rectangle2 square = SplitArrowPictures.GetSquare(arrow, split, half);
            float inset = SplitArrowPictures.PictureMargin * SplitArrowPictures.SquareSize;
            Vector2 ownCorner = CornerPosition(split.GetOwnCorner(half));
            Vector2 diagonalMiddle = new(0.5f);

            Assert.AreEqual(SplitArrowPictures.SquareSize, square.End.X - square.Start.X, 1e-5f, $"{arrow} on the {half} half of {split}: the square is not square.");
            Assert.AreEqual(SplitArrowPictures.SquareSize, square.End.Y - square.Start.Y, 1e-5f, $"{arrow} on the {half} half of {split}: the square is not square.");

            foreach (Vector2 drawingCorner in Corners(square.Start + new Vector2(inset), square.End - new Vector2(inset)))
            {
                // Inside the half: in the sector, and on the side of the diagonal where the half's own corner is.
                bool inSector = drawingCorner.X is >= 0.0f and <= 1.0f && drawingCorner.Y is >= 0.0f and <= 1.0f;
                bool onOwnSide = Vector2.Dot(drawingCorner - diagonalMiddle, ownCorner - diagonalMiddle) >= -1e-5f;
                Assert.IsTrue(inSector && onOwnSide, $"{arrow} on the {half} half of {split}: the drawing reaches {drawingCorner}, outside the half.");
            }
        }
    }

    [TestMethod]
    public void EveryPlacedPictureSitsWhereItMarksWhatMoves()
    {
        foreach ((ArrowType arrow, DiagonalSplit split, SurfaceHalf half) in PicturedHalves())
        {
            Rectangle2 square = SplitArrowPictures.GetSquare(arrow, split, half);
            Vector2 centre = (square.Start + square.End) / 2.0f;
            SectorEdge ownCorner = split.GetOwnCorner(half);
            SectorEdge[] moved = [.. s_corners.Where(corner => (SectorArrowEdit.MovedCorners(arrow, split, half) & corner.ToCorners()) != 0)];
            string where = $"{arrow} on the {half} half of {split}";

            if (moved.Length == 1)
            {
                // A corner arrow sits nearer the corner it moves than any other corner.
                SectorEdge nearest = s_corners.MinBy(corner => Vector2.Distance(centre, CornerPosition(corner)));
                Assert.AreEqual(moved[0], nearest, $"{where}: the picture is nearest the corner {nearest}, not the corner it moves.");
            }
            else if (moved.Contains(ownCorner))
            {
                // An edge arrow sits in the middle of the side it moves.
                Assert.AreEqual(Vector2.Distance(centre, CornerPosition(moved[0])), Vector2.Distance(centre, CornerPosition(moved[1])), 1e-5f, $"{where}: the picture is not in the middle of the side.");
            }
            else if (moved.Length == 2)
            {
                // The arrow across the diagonal sits at the middle of the diagonal, on the half's side of it.
                Vector2 farCorner = Vector2.Lerp(square.End, square.Start, CornerPosition(ownCorner));
                Assert.IsTrue(Vector2.Distance(farCorner, new Vector2(0.5f)) < 1e-5f, $"{where}: the far corner of the square is at {farCorner}, not at the middle of the diagonal.");
            }
        }
    }

    [TestMethod]
    public void ThePicturesOfTheHalvesDrawNothingInTheirMargin()
    {
        foreach (SectorTexture picture in PicturedHalves().Select(item => SplitArrowPictures.Get(item.Arrow, item.Split, item.Half)).Distinct())
        {
            ImageC image = ViewportTextures.Load(picture);
            int margin = (int)MathF.Floor(SplitArrowPictures.PictureMargin * image.Width);

            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                {
                    if (x >= margin && x < image.Width - margin && y >= margin && y < image.Height - margin)
                        continue;

                    ColorC pixel = image.GetPixel(x, y);
                    Assert.IsTrue(pixel.R == 0 && pixel.G == 0 && pixel.B == 0, $"{picture} draws at ({x}, {y}), in the margin the placement keeps free.");
                }
            }
        }
    }

    // Every half of every split that shows a picture for some arrow.
    private static IEnumerable<(ArrowType Arrow, DiagonalSplit Split, SurfaceHalf Half)> PicturedHalves()
    {
        foreach (ArrowType arrow in Enum.GetValues<ArrowType>())
        {
            foreach (DiagonalSplit split in new[] { DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn })
            {
                foreach (SurfaceHalf half in new[] { SurfaceHalf.Main, SurfaceHalf.Step })
                {
                    if (SplitArrowPictures.Get(arrow, split, half) != SectorTexture.None)
                        yield return (arrow, split, half);
                }
            }
        }
    }

    private static IEnumerable<Vector2> Corners(Vector2 start, Vector2 end)
        => [start, new Vector2(end.X, start.Y), end, new Vector2(start.X, end.Y)];

    // The place of a corner in the sector, X east and Y south, as the pictures are laid out.
    private static Vector2 CornerPosition(SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => new Vector2(0.0f, 0.0f),
        SectorEdge.XpZp => new Vector2(1.0f, 0.0f),
        SectorEdge.XpZn => new Vector2(1.0f, 1.0f),
        _ => new Vector2(0.0f, 1.0f)
    };
}
