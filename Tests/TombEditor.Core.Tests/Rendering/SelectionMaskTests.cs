using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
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
    public void TheBitsFollowTheSectorsOfTheBoundsRowByRow()
    {
        var region = new SectorRegion(new RectangleInt2(2, 5, 4, 6)).Without(new VectorInt2(3, 5)).Without(new VectorInt2(2, 6));

        // Row z = 5: x = 2 and 4 (bits 0 and 2); row z = 6: x = 3 and 4 (bits 4 and 5).
        CollectionAssert.AreEqual(new[] { 0b110101u }, SelectionMask.Pack(region));
    }

    [TestMethod]
    public void AMaskOfMoreThanOneWordKeepsTheSectorsOfTheLastWord()
    {
        var region = new SectorRegion(new RectangleInt2(0, 0, 39, 0)).Without(new VectorInt2(1, 0));
        uint[] words = SelectionMask.Pack(region);

        Assert.AreEqual(2, words.Length);
        Assert.AreEqual(0xFFFFFFFDu, words[0]);
        Assert.AreEqual(0xFFu, words[1]);
        CollectionAssert.AreEqual(new[] { 0u }, SelectionMask.Pack(SectorRegion.Empty));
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
