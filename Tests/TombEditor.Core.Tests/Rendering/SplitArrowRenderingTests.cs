using System.Numerics;
using TombEditor.Rendering;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// The selection arrows on split sectors, drawn from above (floors) and from below (ceilings): each half shows its own picture inside itself, and a sector without a diagonal split,
/// even one drawn as two triangles because it is not flat, shows the picture of the whole sector as before.
/// </summary>
[TestClass]
public sealed class SplitArrowRenderingTests
{
    // The view covers the sectors (1, 1)-(8, 8) of the room.
    private const int FirstSector = 1;
    private const int SectorsAcross = 8;
    private const int PixelsPerSector = 96;
    private const int ImageSize = SectorsAcross * PixelsPerSector;

    // Pixels this close to a sector's border or diagonal belong to the grid lines.
    private const int Margin = 3;

    private const int StepRow = 7;
    private const int WallRow = 5;
    private const int QuadRow = 2;
    private static readonly VectorInt2 s_bentQuad = new(1, QuadRow);
    private static readonly VectorInt2 s_flatQuad = new(3, QuadRow);
    private static readonly VectorInt2 s_halfSelected = new(8, StepRow);

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void EachHalfShowsItsArrowInsideItselfAndOtherSectorsKeepTheWholePicture()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        BuildSplitSectors(room);

        var colors = new SectorColoringInfo(new ColorScheme { ColorSelection = new Vector4(0, 1, 0, 1), ColorFloor = new Vector4(0.5f, 0.5f, 0.5f, 1) });

        // An area of whole sectors keeps the shape of its steps; one with a selected half does not.
        var area = new SectorRegion(new RectangleInt2(FirstSector, FirstSector, FirstSector + SectorsAcross - 1, FirstSector + SectorsAcross - 1));
        SectorRegion areaWithHalf = area.WithPart(s_halfSelected, SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.QA));

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        byte[] Draw(bool ceiling, ArrowType arrow, SplitArrowFit fit, bool keepsSteps)
        {
            renderer.SplitArrowFit = fit;
            float centre = (FirstSector + SectorsAcross / 2.0f) * Level.SectorSizeUnit;
            Vector3 target = room.WorldPos + new Vector3(centre, 0, centre);
            Vector3 eye = target + Vector3.UnitY * (ceiling ? -1024.0f : 4096.0f);
            var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
            var projection = Matrix4x4.CreateLookAtLeftHanded(eye, target, Vector3.UnitZ) *
                Matrix4x4.CreateOrthographicLeftHanded(SectorsAcross * Level.SectorSizeUnit, SectorsAcross * Level.SectorSizeUnit, 1, 8192);
            var scene = new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, room,
                keepsSteps ? area : areaWithHalf, SectorSelection.None.Bounds, arrow, colors, false, false, false, false, false, false, false,
                false, false, false, false, EditorMode.Geometry, 1.5f / 1024.0f);
            byte[] pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));

            // Seen from below, east is on the left; turn the picture over so that both read as a plan.
            return ceiling ? MirrorRows(pixels) : pixels;
        }

        foreach (bool ceiling in new[] { false, true })
        {
            foreach (ArrowType arrow in Enum.GetValues<ArrowType>())
            {
                byte[] triangle = Draw(ceiling, arrow, SplitArrowFit.Triangle, keepsSteps: false);
                byte[] unstretched = Draw(ceiling, arrow, SplitArrowFit.Unstretched, keepsSteps: false);
                byte[] kept = Draw(ceiling, arrow, SplitArrowFit.Unstretched, keepsSteps: true);
                string surfaceName = ceiling ? "ceiling" : "floor";

                WritePicture(triangle, $"split-arrows-{surfaceName}-triangle-{arrow}.png");
                WritePicture(unstretched, $"split-arrows-{surfaceName}-unstretched-{arrow}.png");
                WritePicture(kept, $"split-arrows-{surfaceName}-kept-{arrow}.png");

                foreach (DiagonalSplit split in Splits())
                {
                    foreach (bool isWall in new[] { false, true })
                    {
                        AssertHalvesShowTheirArrows(triangle, arrow, split, isWall, inSquare: false, keepsStep: false, $"{surfaceName} {arrow}, whole half");
                        AssertHalvesShowTheirArrows(unstretched, arrow, split, isWall, inSquare: true, keepsStep: false, $"{surfaceName} {arrow}, unstretched");
                        AssertHalvesShowTheirArrows(kept, arrow, split, isWall, inSquare: true, keepsStep: !isWall, $"{surfaceName} {arrow}, steps that keep their shape");
                    }
                }

                AssertSectorsMatch(triangle, s_flatQuad, unstretched, s_flatQuad, $"{surfaceName} {arrow}: the flat sector in both fits");
                AssertSectorsMatch(triangle, s_bentQuad, triangle, s_flatQuad, $"{surfaceName} {arrow}: the bent sector and the flat one");
                AssertSectorsMatch(unstretched, s_bentQuad, unstretched, s_flatQuad, $"{surfaceName} {arrow}: the bent sector and the flat one");
            }
        }

        AssertNoValidationErrors(device);
    }

    // A row of diagonal steps and a row of diagonal walls, one per split from west to east with a sector between them, on the floor and the ceiling; and a sector that is not flat,
    // without a split.
    private static void BuildSplitSectors(Room room)
    {
        foreach (DiagonalSplit split in Splits())
        {
            Sector step = room.Sectors[SplitColumn(split), StepRow];
            step.Floor.DiagonalSplit = split;
            step.Ceiling.DiagonalSplit = split;
            SectorEdge flatCorner = split.GetApex();
            step.Floor.SetHeight(flatCorner, step.Floor.GetHeight(flatCorner) + 256);
            step.Ceiling.SetHeight(flatCorner, step.Ceiling.GetHeight(flatCorner) - 256);

            Sector wall = room.Sectors[SplitColumn(split), WallRow];
            wall.Type = SectorType.Wall;
            wall.Floor.DiagonalSplit = split;
            wall.Ceiling.DiagonalSplit = split;
        }

        room.Sectors[s_halfSelected.X, s_halfSelected.Y].Floor.DiagonalSplit = DiagonalSplit.XnZp;

        Sector bent = room.Sectors[s_bentQuad.X, s_bentQuad.Y];
        bent.Floor.XnZp += 256;
        bent.Ceiling.XnZp -= 256;
        room.BuildGeometry();
    }

    private static IEnumerable<DiagonalSplit> Splits()
        => [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    private static int SplitColumn(DiagonalSplit split)
        => FirstSector + ((int)split - 1) * 2;

    // A half shows a picture exactly when the rule gives it one, and with the unstretched fit only inside the square the rule places it in. The solid half of a diagonal wall is not
    // drawn.
    private static void AssertHalvesShowTheirArrows(byte[] pixels, ArrowType arrow, DiagonalSplit split, bool isWall, bool inSquare, bool keepsStep, string label)
    {
        var sector = new VectorInt2(SplitColumn(split), isWall ? WallRow : StepRow);

        foreach (SurfaceHalf half in new[] { SurfaceHalf.Step, SurfaceHalf.Main })
        {
            if (isWall && half == SurfaceHalf.Main)
                continue;

            SectorTexture picture = SplitArrowPictures.Get(arrow, split, half, keepsStep);
            Rectangle2 square = SplitArrowPictures.GetSquare(arrow, split, half, keepsStep);
            SectorEdge corner = split.GetOwnCorner(half);
            Vector2 cornerUv = SplitArrowPictures.CornerPosition(corner);
            Vector2 otherCornerUv = Vector2.One - cornerUv;
            int arrowPixels = 0;
            string where = $"{label}: the {half} half of the {(isWall ? "wall" : "step")} {split}";

            foreach ((int px, int py, Vector2 uv) in PixelsOf(sector))
            {
                // The half is the side of the diagonal nearer its corner.
                float toCorner = Vector2.Distance(uv, cornerUv);
                float toOtherCorner = Vector2.Distance(uv, otherCornerUv);

                if (MathF.Abs(toCorner - toOtherCorner) * PixelsPerSector < Margin * 1.5f || toCorner > toOtherCorner)
                    continue;

                if (!IsArrowColour(pixels, px, py))
                    continue;

                arrowPixels++;

                if (inSquare)
                {
                    // The square is packed in 255ths of the sector for the shader, and a pixel at its side may round either way.
                    float tolerance = 1.5f / PixelsPerSector;
                    bool inside = uv.X >= square.Start.X - tolerance && uv.X <= square.End.X + tolerance && uv.Y >= square.Start.Y - tolerance && uv.Y <= square.End.Y + tolerance;
                    Assert.IsTrue(inside, $"{where}: the arrow pixel ({px}, {py}) lies outside the square {square.Start}-{square.End}.");
                }
            }

            if (picture == SectorTexture.None)
                Assert.AreEqual(0, arrowPixels, $"{where} shows a picture; the rule gives it none.");
            else
                Assert.IsTrue(arrowPixels > 20, $"{where} shows no picture; the rule gives it {picture}.");
        }
    }

    // Every pixel of one sector away from the grid lines equals the pixel at the same place in the other sector. Where two sectors are cut into triangles differently, the point
    // sampler can pick the neighbouring texel of the picture at its soft edges, so a pixel may differ by one step of that edge, never by the picture against the fill.
    private static void AssertSectorsMatch(byte[] pixels, VectorInt2 sector, byte[] otherPixels, VectorInt2 otherSector, string label)
    {
        const int EdgeStep = 48;

        int offsetX = (otherSector.X - sector.X) * PixelsPerSector;
        int offsetY = (sector.Y - otherSector.Y) * PixelsPerSector;

        foreach ((int px, int py, Vector2 uv) in PixelsOf(sector))
        {
            // Either diagonal may be drawn on a sector that is not flat.
            if (MathF.Abs(uv.X - uv.Y) * PixelsPerSector < Margin * 1.5f || MathF.Abs(uv.X + uv.Y - 1.0f) * PixelsPerSector < Margin * 1.5f)
                continue;

            int offset = (py * ImageSize + px) * 4;
            int otherOffset = ((py + offsetY) * ImageSize + px + offsetX) * 4;

            for (int channel = 0; channel < 3; channel++)
            {
                int difference = Math.Abs(otherPixels[otherOffset + channel] - pixels[offset + channel]);
                Assert.IsTrue(difference <= EdgeStep, $"{label}: the pixel ({px}, {py}) differs by {difference}.");
            }
        }
    }

    // The pixels of a sector away from its border, with their place in the sector: X east, Y south, from 0 to 1, as the arrow pictures are laid out.
    private static IEnumerable<(int Px, int Py, Vector2 Uv)> PixelsOf(VectorInt2 sector)
    {
        int left = (sector.X - FirstSector) * PixelsPerSector;
        int top = (FirstSector + SectorsAcross - 1 - sector.Y) * PixelsPerSector;

        for (int y = Margin; y < PixelsPerSector - Margin; y++)
        {
            for (int x = Margin; x < PixelsPerSector - Margin; x++)
                yield return (left + x, top + y, new Vector2((x + 0.5f) / PixelsPerSector, (y + 0.5f) / PixelsPerSector));
        }
    }

    // The pictures are white over the green selection colour; the selection colour and its grid lines have no red.
    private static bool IsArrowColour(byte[] pixels, int px, int py)
        => pixels[(py * ImageSize + px) * 4 + 2] > 100;

    private static byte[] MirrorRows(byte[] pixels)
    {
        var mirrored = new byte[pixels.Length];

        for (int y = 0; y < ImageSize; y++)
        {
            for (int x = 0; x < ImageSize; x++)
                Array.Copy(pixels, (y * ImageSize + x) * 4, mirrored, (y * ImageSize + ImageSize - 1 - x) * 4, 4);
        }

        return mirrored;
    }

    // Writes the picture to the folder of the variable TOMBEDITOR_RENDER_DIR, so it can be looked at; it does nothing without the variable.
    private static void WritePicture(byte[] pixels, string fileName)
    {
        string? folder = Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR");

        if (string.IsNullOrEmpty(folder))
            return;

        Directory.CreateDirectory(folder);
        ImageC.FromByteArray(pixels, ImageSize, ImageSize).SaveToFile(Path.Combine(folder, fileName));
    }
}
