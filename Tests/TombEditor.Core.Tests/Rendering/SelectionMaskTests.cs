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

namespace TombEditor.Tests.Rendering;

/// <summary>
/// A selection of another shape than a rectangle as the room shader reads it: the packed bits, and a room drawn from above with such a selection, where the selection colour must cover
/// the selected sectors and no other.
/// </summary>
[TestClass]
public sealed class SelectionMaskTests
{
    // The view from above covers the sectors (1, 1)-(8, 8) of the room, 32 pixels to a sector.
    private const int FirstSector = 1;
    private const int SectorsAcross = 8;
    private const int PixelsPerSector = 32;
    private const int ImageSize = SectorsAcross * PixelsPerSector;

    // A square with a hole, a missing corner, and two sectors on their own (one touches the square at a corner only).
    private static readonly SectorRegion s_shape = new SectorRegion(new RectangleInt2(1, 1, 6, 6))
        .Except(new RectangleInt2(3, 3, 4, 4))
        .Without(new VectorInt2(1, 6))
        .With(new VectorInt2(7, 7))
        .With(new VectorInt2(8, 2));

    [TestMethod]
    public void TheBytesFollowTheSectorsOfTheBoundsRowByRow()
    {
        var region = new SectorRegion(new RectangleInt2(2, 5, 4, 6)).Without(new VectorInt2(3, 5)).Without(new VectorInt2(2, 6));

        // Row z = 5: x = 2 and 4 (bytes 0 and 2); row z = 6: x = 3 and 4 (bytes 4 and 5, in the second word).
        CollectionAssert.AreEqual(new[] { 0x00010001u, 0x00000101u }, SelectionMask.Pack(region, null, ArrowType.EntireFace));
    }

    [TestMethod]
    public void AMaskOfMoreThanOneWordKeepsTheSectorsOfTheLastWord()
    {
        var region = new SectorRegion(new RectangleInt2(0, 0, 9, 0)).Without(new VectorInt2(1, 0));
        uint[] words = SelectionMask.Pack(region, null, ArrowType.EntireFace);

        CollectionAssert.AreEqual(new[] { 0x01010001u, 0x01010101u, 0x00000101u }, words);
        CollectionAssert.AreEqual(new[] { 0u }, SelectionMask.Pack(SectorRegion.Empty, null, ArrowType.EntireFace));
    }

    [TestMethod]
    public void AHalfPacksItsSurfaceAndCornerAndAStaleHalfPacksTheWholeSector()
    {
        var level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        room.Sectors[2, 2].Ceiling.DiagonalSplit = DiagonalSplit.XpZn;
        room.Sectors[3, 2].Type = SectorType.Wall;
        room.Sectors[3, 2].Floor.DiagonalSplit = DiagonalSplit.XnZp;
        room.Sectors[3, 2].Ceiling.DiagonalSplit = DiagonalSplit.XnZp;

        SectorRegion region = new SectorRegion(new RectangleInt2(1, 2, 4, 2))
            .WithPart(new VectorInt2(2, 2), SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.WS))
            .WithPart(new VectorInt2(3, 2), SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.QA))
            .WithPart(new VectorInt2(4, 2), SectorPart.Half(SectorEdge.XpZp, SectorVerticalPart.QA));

        uint[] words = SelectionMask.Pack(region, room, null);
        uint ceilingHalf = SelectionMask.Selected | SelectionMask.Half | SelectionMask.Ceiling | ((uint)SectorEdge.XnZp << SelectionMask.CornerShift);
        uint wallSolidHalf = SelectionMask.Selected | SelectionMask.Half | ((uint)SectorEdge.XnZp << SelectionMask.CornerShift) | SelectionMask.DiagonalFaces;

        // (1, 2) whole; (2, 2) the ceiling half at XnZp; (3, 2) the solid half of a diagonal wall; (4, 2) a half on a floor without a split reads as the whole sector.
        CollectionAssert.AreEqual(new[] { SelectionMask.Selected | (ceilingHalf << 8) | (wallSolidHalf << 16) | (SelectionMask.Selected << 24) }, words);
        CollectionAssert.AreEqual(new[] { 0x01010101u }, SelectionMask.Pack(region, null, null), "Without a room every half is drawn whole.");

        // In the geometry view the whole face moves a half whole, so the half shows no picture.
        uint[] wholeFace = SelectionMask.Pack(region, room, ArrowType.EntireFace);
        Assert.AreEqual(ceilingHalf | SelectionMask.MovesWhole, (wholeFace[0] >> 8) & 255u);
        Assert.AreEqual(SelectionMask.Selected, wholeFace[0] & 255u, "A whole sector keeps the picture of its tile.");
    }

    [TestMethod]
    public void AnEdgeOrACornerArrowOfTheGeometryViewDrawsAHalfAsTheWholeSectorThatItMoves()
    {
        var level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        room.Sectors[2, 2].Floor.DiagonalSplit = DiagonalSplit.XpZn;

        SectorRegion region = new SectorRegion(new RectangleInt2(1, 2, 2, 2)).WithPart(new VectorInt2(2, 2), SectorPart.Half(SectorEdge.XnZp, SectorVerticalPart.QA));
        uint wholeSectors = SelectionMask.Selected | (SelectionMask.Selected << 8);

        // The edge and corner arrows move corners that both halves share, so the edit and the picture take the whole sector.
        foreach (ArrowType arrow in new[] { ArrowType.EdgeN, ArrowType.EdgeW, ArrowType.CornerNE, ArrowType.CornerSW })
            CollectionAssert.AreEqual(new[] { wholeSectors }, SelectionMask.Pack(region, room, arrow), arrow.ToString());

        // Texturing takes the half whatever the arrow is, so the texture views keep drawing it.
        Assert.AreNotEqual(SelectionMask.Selected, (SelectionMask.Pack(region, room, null)[0] >> 8) & 255u);
    }

    [TestMethod]
    public void ASelectionThatReachesPastTheRoomPacksItsSectorsWithoutReadingTheRoom()
    {
        var level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];

        // A room that shrank under the selection keeps the selection until the editor replaces it.
        var region = new SectorRegion(new RectangleInt2(room.NumXSectors - 1, 0, room.NumXSectors + 1, 0)).Without(new VectorInt2(room.NumXSectors, 0));

        CollectionAssert.AreEqual(new[] { SelectionMask.Selected | (SelectionMask.Selected << 16) }, SelectionMask.Pack(region, room, ArrowType.EntireFace));
    }

    [TestMethod]
    public void TheFaceHalfCodeNamesTheTriangleOfASplitSurfaceAndTheDiagonalFaces()
    {
        var sector = new Sector(0, 12 * Level.FullClickHeight);
        Assert.AreEqual(0u, SelectionMask.FaceHalfCode(sector, SectorFace.Floor), "A surface without a split has no half.");
        Assert.AreEqual(0u, SelectionMask.FaceHalfCode(sector, SectorFace.Wall_PositiveX_QA));
        Assert.AreEqual(SelectionMask.DiagonalFaceCode, SelectionMask.FaceHalfCode(sector, SectorFace.Wall_Diagonal_Middle));

        sector.Floor.DiagonalSplit = DiagonalSplit.XpZn;
        sector.Ceiling.DiagonalSplit = DiagonalSplit.XnZp;

        foreach (SectorFace face in new[] { SectorFace.Floor, SectorFace.Floor_Triangle2, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2 })
        {
            SectorPart half = SectorHalf.FromFace(sector, face);
            uint expected = 1u + (half.Surface == SectorVerticalPart.WS ? 1u : 0u) + ((uint)half.Corner << 1);

            Assert.AreEqual(expected, SelectionMask.FaceHalfCode(sector, face), face.ToString());
        }
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void TheSelectionColourCoversTheSelectedSectorsOfAShapeAndNoOther()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Enable Vulkan validation to run the rendering test.");

        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        room.BuildGeometry();

        float centre = (FirstSector + SectorsAcross / 2.0f) * Level.SectorSizeUnit;
        var target = room.WorldPos + new Vector3(centre, 0, centre);
        var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        var projection = Matrix4x4.CreateLookAtLeftHanded(target + Vector3.UnitY * 512, target, Vector3.UnitZ) *
            Matrix4x4.CreateOrthographicLeftHanded(SectorsAcross * Level.SectorSizeUnit, SectorsAcross * Level.SectorSizeUnit, 1, 1024);
        var colors = new SectorColoringInfo(new ColorScheme { ColorSelection = new Vector4(0, 1, 0, 1), ColorFloor = new Vector4(0.5f, 0.5f, 0.5f, 1) });

        using var device = new VkDevice(WindowSystem.Headless);
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        byte[] Draw(SectorRegion selection)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, room,
                selection, SectorSelection.None.Bounds, ArrowType.EntireFace, colors, false, false, false, false, false, false, false,
                false, false, false, false, EditorMode.Geometry, 1.5f / 1024.0f);
            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        byte[] shape = Draw(s_shape);
        WritePicture(shape, "selection-mask.png");
        AssertSelectionColourCovers(shape, s_shape);

        // A rectangle after a shape reads no mask, and the same shape again is drawn the same.
        var bounds = new SectorRegion(s_shape.Bounds);
        AssertSelectionColourCovers(Draw(bounds), bounds);
        CollectionAssert.AreEqual(shape, Draw(s_shape));

        // Another shape in the same bounds is a new mask.
        SectorRegion other = s_shape.With(new VectorInt2(3, 3));
        AssertSelectionColourCovers(Draw(other), other);
        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    // Every pixel away from the grid lines that shows the selection colour lies on a selected sector, and the middle of every sector shows it exactly when the sector is selected.
    private static void AssertSelectionColourCovers(byte[] pixels, SectorRegion selection)
    {
        for (int py = 0; py < ImageSize; py++)
        {
            for (int px = 0; px < ImageSize; px++)
            {
                int inSectorX = px % PixelsPerSector;
                int inSectorY = py % PixelsPerSector;

                if (inSectorX < 3 || inSectorX > PixelsPerSector - 4 || inSectorY < 3 || inSectorY > PixelsPerSector - 4)
                    continue;

                VectorInt2 sector = SectorAt(px, py);
                bool coloured = IsSelectionColour(pixels, px, py);

                Assert.AreEqual(selection.Contains(sector), coloured, $"The pixel ({px}, {py}) on the sector {sector}.");
            }
        }
    }

    // The view looks down with Z up the picture and X to the right.
    private static VectorInt2 SectorAt(int px, int py)
        => new(FirstSector + px / PixelsPerSector, FirstSector + SectorsAcross - 1 - py / PixelsPerSector);

    private static bool IsSelectionColour(byte[] pixels, int px, int py)
    {
        int offset = (py * ImageSize + px) * 4;
        byte blue = pixels[offset], green = pixels[offset + 1], red = pixels[offset + 2];
        return green > 200 && red < 60 && blue < 60;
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
