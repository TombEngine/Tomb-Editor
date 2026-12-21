using System.Numerics;
using TombEditor.Rendering;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// A selection that holds one diagonal half of split sectors, drawn from above (floors) and from below (ceilings), in the geometry view and in the texture view: only the triangle of
/// each selected half shows the selection, never the other half of its sector and never the other surface.
/// </summary>
[TestClass]
public sealed class SelectionHalvesRenderingTests
{
    // The view covers the sectors (1, 1)-(8, 8) of the room.
    private const int FirstSector = 1;
    private const int SectorsAcross = 8;
    private const int PixelsPerSector = 48;
    private const int ImageSize = SectorsAcross * PixelsPerSector;

    // Pixels this close to a sector's border or diagonal belong to the grid lines.
    private const int Margin = 4;

    private const int StepRow = 6;
    private const int WallRow = 3;
    private static readonly VectorInt2 s_wall = new(FirstSector + 2, WallRow);
    private static readonly VectorInt2 s_whole = new(FirstSector + 6, WallRow);

    [TestMethod]
    [TestCategory("Vulkan")]
    public void OnlyTheTriangleOfASelectedHalfShowsTheSelection()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Enable Vulkan validation to run the rendering test.");

        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        BuildSplitSectors(room);

        var colors = new SectorColoringInfo(new ColorScheme { ColorSelection = new Vector4(0, 1, 0, 1), ColorFloor = new Vector4(0.5f, 0.5f, 0.5f, 1) });

        using var device = new VkDevice(WindowSystem.Headless);
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        byte[] Draw(SectorRegion selection, bool fromBelow, EditorMode mode)
        {
            float centre = (FirstSector + SectorsAcross / 2.0f) * Level.SectorSizeUnit;
            Vector3 target = room.WorldPos + new Vector3(centre, 0, centre);
            Vector3 eye = target + Vector3.UnitY * (fromBelow ? -1024.0f : 4096.0f);
            var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
            var projection = Matrix4x4.CreateLookAtLeftHanded(eye, target, Vector3.UnitZ) *
                Matrix4x4.CreateOrthographicLeftHanded(SectorsAcross * Level.SectorSizeUnit, SectorsAcross * Level.SectorSizeUnit, 1, 8192);
            var scene = new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, room,
                selection, SectorSelection.None.Bounds, ArrowType.EntireFace, colors, false, false, false, false, false, false, false,
                false, false, false, false, mode, 1.5f / 1024.0f);
            byte[] pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));

            // Seen from below, east is on the left; turn the picture over so that both read as a plan.
            return fromBelow ? MirrorRows(pixels) : pixels;
        }

        SectorRegion floorHalves = SelectHalves(room, SectorVerticalPart.QA, SplitHalf.Sloped);
        SectorRegion ceilingHalves = SelectHalves(room, SectorVerticalPart.WS, SplitHalf.Flat);
        var checks = new List<Action>();
        var pictures = new List<byte[]>();

        foreach (EditorMode mode in new[] { EditorMode.Geometry, EditorMode.FaceEdit })
        {
            byte[]? unselectedFloor = mode == EditorMode.Geometry ? null : Draw(SectorRegion.Empty, false, mode);
            byte[]? unselectedCeiling = mode == EditorMode.Geometry ? null : Draw(SectorRegion.Empty, true, mode);

            foreach ((SectorRegion selection, string name) in new[] { (floorHalves, "floor halves"), (ceilingHalves, "ceiling halves") })
            {
                byte[] floor = Draw(selection, false, mode);
                byte[] ceiling = Draw(selection, true, mode);
                string label = $"{mode}, {name}";

                checks.Add(() => AssertOnlySelectedTrianglesShow(floor, unselectedFloor, selection, SectorVerticalPart.QA, $"{label}, from above"));
                checks.Add(() => AssertOnlySelectedTrianglesShow(ceiling, unselectedCeiling, selection, SectorVerticalPart.WS, $"{label}, from below"));
                pictures.Add(selection == floorHalves ? floor : ceiling);
            }
        }

        // The pictures first, so a failure can be looked at: the floor halves from above and the ceiling halves from below, in the geometry view, then in the texture view.
        WriteContactSheet(pictures, "selection-halves.png");

        foreach (Action check in checks)
            check();

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    // A row of diagonal steps, one per split from west to east with a sector between them, split on the floor and the ceiling; a diagonal wall; all of them textured grey, so the
    // texture view draws them.
    private static void BuildSplitSectors(Room room)
    {
        foreach (DiagonalSplit split in Splits())
        {
            Sector step = room.Sectors[SplitColumn(split), StepRow];
            step.Floor.DiagonalSplit = split;
            step.Ceiling.DiagonalSplit = split;
            SectorEdge flatCorner = SplitHalves.OffCorner(split, SplitHalf.Flat);
            step.Floor.SetHeight(flatCorner, step.Floor.GetHeight(flatCorner) + 256);
            step.Ceiling.SetHeight(flatCorner, step.Ceiling.GetHeight(flatCorner) - 256);
        }

        Sector wall = room.Sectors[s_wall.X, s_wall.Y];
        wall.Type = SectorType.Wall;
        wall.Floor.DiagonalSplit = DiagonalSplit.XpZn;
        wall.Ceiling.DiagonalSplit = DiagonalSplit.XpZn;

        var grey = ImageC.CreateNew(1, 1);
        grey.SetPixel(0, 0, 128, 128, 128);
        var texture = new TextureArea { Texture = new WadTexture(grey), TexCoord1 = Vector2.UnitX, TexCoord2 = Vector2.One, TexCoord3 = Vector2.UnitY };

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                foreach (SectorFace face in new[] { SectorFace.Floor, SectorFace.Floor_Triangle2, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2 })
                    room.Sectors[x, z].SetFaceTexture(face, texture);
            }
        }

        room.BuildGeometry();
    }

    // One half of every step on a surface: the given half on the splits XnZp and XpZn, the other half on XpZp and XnZn; the open half of the diagonal wall; and a whole sector.
    private static SectorRegion SelectHalves(Room room, SectorVerticalPart surface, SplitHalf half)
    {
        SectorRegion region = new SectorRegion(new RectangleInt2(s_whole, s_whole));

        foreach (DiagonalSplit split in Splits())
        {
            SplitHalf picked = split is DiagonalSplit.XnZp or DiagonalSplit.XpZn ? half : (SplitHalf)(1 - (int)half);
            region = region.WithPart(new VectorInt2(SplitColumn(split), StepRow), SectorPart.Half(SplitHalves.OffCorner(split, picked), surface));
        }

        region = region.WithPart(s_wall, SectorPart.Half(SplitHalves.OffCorner(DiagonalSplit.XpZn, SplitHalf.Flat), surface));
        Assert.IsTrue(region.Cells.Where(cell => cell.Part.IsHalf).All(cell => cell.Part.IsValidOn(room.Sectors[cell.Position.X, cell.Position.Y])));
        return region;
    }

    private static IEnumerable<DiagonalSplit> Splits()
        => [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    private static int SplitColumn(DiagonalSplit split)
        => FirstSector + ((int)split - 1) * 2;

    // On every sector of the view, a pixel away from the grid lines shows the selection exactly when its triangle is selected: the whole sector, or the half of the drawn surface that
    // holds the pixel. The geometry view fills a selected face with the selection colour; the texture view tints it, so the pixel is compared with the picture without a selection.
    private static void AssertOnlySelectedTrianglesShow(byte[] pixels, byte[]? unselected, SectorRegion selection, SectorVerticalPart drawnSurface, string label)
    {
        for (int x = FirstSector; x < FirstSector + SectorsAcross; x++)
        {
            for (int z = FirstSector; z < FirstSector + SectorsAcross; z++)
            {
                var sector = new VectorInt2(x, z);
                SectorPart part = selection.PartAt(sector);
                int shown = 0, expected = 0;

                foreach ((int px, int py, Vector2 uv) in PixelsOf(sector))
                {
                    bool? inside = IsSelected(part, drawnSurface, uv);

                    if (inside is not { } selected)
                        continue;

                    bool showsSelection = unselected is null ? IsSelectionColour(pixels, px, py) : IsTinted(pixels, unselected, px, py);

                    Assert.AreEqual(selected, showsSelection, $"{label}: the pixel ({px}, {py}) of the sector {sector} ({part}).");
                    shown += showsSelection ? 1 : 0;
                    expected += selected ? 1 : 0;
                }

                Assert.AreEqual(expected, shown, $"{label}: the sector {sector}.");
            }
        }
    }

    // Whether a pixel of a sector shows the selection: null for a pixel on the diagonal of a half, which belongs to neither triangle.
    private static bool? IsSelected(SectorPart part, SectorVerticalPart drawnSurface, Vector2 uv)
    {
        if (part.IsNone)
            return false;

        if (part.IsWhole)
            return true;

        Vector2 corner = CornerUv(part.Corner);
        float toCorner = Vector2.Distance(uv, corner);
        float toOtherCorner = Vector2.Distance(uv, Vector2.One - corner);

        if (MathF.Abs(toCorner - toOtherCorner) * PixelsPerSector < Margin * 1.5f)
            return null;

        return part.Surface == drawnSurface && toCorner < toOtherCorner;
    }

    // The pixels of a sector away from its border, with their place in the sector: X east, Y south, from 0 to 1.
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

    private static Vector2 CornerUv(SectorEdge corner) => corner switch
    {
        SectorEdge.XnZp => new Vector2(0, 0),
        SectorEdge.XpZp => new Vector2(1, 0),
        SectorEdge.XpZn => new Vector2(1, 1),
        _ => new Vector2(0, 1)
    };

    // The selection colour is pure green; the level half of a diagonal step and the open half of a diagonal wall draw it dimmed.
    private static bool IsSelectionColour(byte[] pixels, int px, int py)
    {
        int offset = (py * ImageSize + px) * 4;
        byte blue = pixels[offset], green = pixels[offset + 1], red = pixels[offset + 2];
        return green > 150 && red < 60 && blue < 60;
    }

    // The texture view adds a tenth of the selection colour to a selected face.
    private static bool IsTinted(byte[] pixels, byte[] unselected, int px, int py)
    {
        int green = (py * ImageSize + px) * 4 + 1;
        return pixels[green] - unselected[green] > 12;
    }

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

    // Writes the pictures side by side to the folder of the variable TOMBEDITOR_RENDER_DIR, so they can be looked at; it does nothing without the variable.
    private static void WriteContactSheet(IReadOnlyList<byte[]> pictures, string fileName)
    {
        string? folder = Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR");

        if (string.IsNullOrEmpty(folder))
            return;

        int width = ImageSize * pictures.Count;
        var sheet = new byte[width * ImageSize * 4];

        for (int index = 0; index < pictures.Count; index++)
        {
            for (int y = 0; y < ImageSize; y++)
                Array.Copy(pictures[index], y * ImageSize * 4, sheet, (y * width + index * ImageSize) * 4, ImageSize * 4);
        }

        Directory.CreateDirectory(folder);
        ImageC.FromByteArray(sheet, width, ImageSize).SaveToFile(Path.Combine(folder, fileName));
    }
}
