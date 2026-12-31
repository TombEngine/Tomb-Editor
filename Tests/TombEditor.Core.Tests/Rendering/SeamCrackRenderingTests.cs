using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Seams;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>The marks of the seam cracks in the 3D view: a line along the edge that a T-junction splits, with a dot at the corner that lies on it.</summary>
[TestClass]
public sealed class SeamCrackRenderingTests
{
    private const int ImageSize = 512;
    private const int Click = 256;

    private static readonly ColorScheme s_scheme = ColorScheme.Default;

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void TheSplitEdgeHasALineAndADot_InTheGeometryViewOnly()
    {
        // A block of two clicks at the wall: the walls on both sides of it are one piece from the floor to the ceiling.
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        room.Sectors[5, room.NumZSectors - 2].Floor = new SectorSurface { XnZp = 2 * Click, XpZp = 2 * Click, XpZn = 2 * Click, XnZn = 2 * Click };
        room.BuildGeometry();

        IReadOnlyList<SeamFinding> cracks = SeamCheck.Check(room);
        Assert.AreEqual(2, cracks.Count, "The room of the test has a crack on each side of the block.");

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        Vector3 target = room.WorldPos + new Vector3(5.5f * Level.SectorSizeUnit, 3 * Click, (room.NumZSectors - 1.0f) * Level.SectorSizeUnit);
        var camera = new ArcBallCamera(target, 0.35f, MathF.PI, -1.57f, 1.57f, 5 * Level.SectorSizeUnit, 10, 100000, 0.9f);
        Matrix4x4 projection = camera.GetViewProjectionMatrix(ImageSize, ImageSize);

        byte[] Draw(bool marks, EditorMode mode, ColorScheme scheme)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, room,
                SectorRegion.Empty, SectorSelection.None.Bounds, ArrowType.EntireFace, new SectorColoringInfo(scheme), false, false, false, false, false, false, false,
                false, false, false, false, mode, 1.5f / 1024.0f, showSeamCracks: marks);

            renderer.InvalidateAllRooms();
            return surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        byte[] marked = Draw(marks: true, EditorMode.Geometry, s_scheme);
        byte[] plain = Draw(marks: false, EditorMode.Geometry, s_scheme);
        byte[] texturing = Draw(marks: true, EditorMode.FaceEdit, s_scheme);

        Write(plain, "seam-cracks-off.png");
        Write(marked, "seam-cracks-on.png");
        Write(Draw(marks: true, EditorMode.Geometry, ColorScheme.Gray), "seam-cracks-gray.png");
        Write(Draw(marks: true, EditorMode.Geometry, ColorScheme.Pastel), "seam-cracks-pastel.png");
        Write(Draw(marks: true, EditorMode.Geometry, ColorScheme.Dark), "seam-cracks-dark.png");

        foreach (SeamFinding crack in cracks)
        {
            int middle = crack.Heights.Single();
            Assert.IsTrue(IsMarked(marked, crack, (middle + crack.Top) / 2), "The line above the corner.");
            Assert.IsTrue(IsMarked(marked, crack, middle), "The dot at the corner.");
            Assert.IsFalse(IsMarked(plain, crack, middle), "Without the switch there are no marks.");
            Assert.IsFalse(IsMarked(texturing, crack, middle), "The texture view has no line and no dot.");
        }

        Assert.IsTrue(MarkedInRow(marked, cracks[0], cracks[0].Heights[0]) > MarkedInRow(marked, cracks[0], (cracks[0].Heights[0] + cracks[0].Top) / 2), "The dot is wider than the line.");
        AssertNoValidationErrors(device);

        (int X, int Y) PixelAt(SeamFinding crack, int height)
        {
            (int dx, int dz) = crack.Corner switch
            {
                SectorEdge.XnZp => (0, 1),
                SectorEdge.XpZp => (1, 1),
                SectorEdge.XpZn => (1, 0),
                _ => (0, 0)
            };

            Vector3 position = room.WorldPos + new Vector3((crack.Sector.X + dx) * Level.SectorSizeUnit, height, (crack.Sector.Y + dz) * Level.SectorSizeUnit);
            Vector4 clip = Vector4.Transform(position, projection);

            return ((int)((clip.X / clip.W + 1.0f) * 0.5f * ImageSize), (int)((1.0f - clip.Y / clip.W) * 0.5f * ImageSize));
        }

        bool IsMarked(byte[] pixels, SeamFinding crack, int height)
        {
            (int x, int y) = PixelAt(crack, height);
            return IsMarkColor(pixels, x, y);
        }

        int MarkedInRow(byte[] pixels, SeamFinding crack, int height)
        {
            (int middle, int y) = PixelAt(crack, height);
            return Enumerable.Range(middle - 20, 41).Count(x => IsMarkColor(pixels, x, y));
        }
    }

    private static bool IsMarkColor(byte[] pixels, int x, int y)
    {
        int offset = (y * ImageSize + x) * 4;
        Vector4 color = s_scheme.ColorSeamCrack * 255.0f;

        return Math.Abs(pixels[offset] - color.Z) <= 2 && Math.Abs(pixels[offset + 1] - color.Y) <= 2 && Math.Abs(pixels[offset + 2] - color.X) <= 2;
    }

    // Writes a picture to the folder of the variable TOMBEDITOR_RENDER_DIR, so it can be looked at; it does nothing without the variable.
    private static void Write(byte[] picture, string fileName)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR") is not { Length: > 0 } folder)
            return;

        Directory.CreateDirectory(folder);
        ImageC.FromByteArray(picture, ImageSize, ImageSize).SaveToFile(Path.Combine(folder, fileName));
    }
}
