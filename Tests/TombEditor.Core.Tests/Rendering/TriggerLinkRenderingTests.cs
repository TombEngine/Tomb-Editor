using System.Numerics;
using TombEditor.Rendering;
using TombEditor.Triggers;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>The lines between the triggers and the objects of the selection in the 3D view.</summary>
[TestClass]
public sealed class TriggerLinkRenderingTests
{
    private const int ImageSize = 768;

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void ALinkIsALineWithAHead_FaintBehindAWall()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];

        // A pillar between the viewer and the middle of the first link.
        for (int x = 9; x <= 10; x++)
            room.Sectors[x, 6].Floor = new SectorSurface { XnZp = 2048, XpZp = 2048, XpZn = 2048, XnZn = 2048 };

        room.BuildGeometry();

        var hidden = new TriggerLink(InRoom(4.5f, 32.0f, 9.5f), InRoom(15.5f, 512.0f, 9.5f));
        var open = new TriggerLink(InRoom(4.5f, 32.0f, 9.5f), InRoom(6.5f, 512.0f, 14.5f));

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        var camera = new ArcBallCamera(InRoom(10.0f, 512.0f, 9.0f), 0.55f, MathF.PI, -1.57f, 1.57f, 13 * Level.SectorSizeUnit, 10, 100000, 0.9f);
        Matrix4x4 projection = camera.GetViewProjectionMatrix(ImageSize, ImageSize);

        byte[] none = Draw([], ColorScheme.Default);
        byte[] links = Draw([hidden, open], ColorScheme.Default);

        Write(links, "trigger-links-default.png");
        Write(Draw([hidden, open], ColorScheme.Gray), "trigger-links-gray.png");
        Write(Draw([hidden, open], ColorScheme.Pastel), "trigger-links-pastel.png");
        Write(Draw([hidden, open], ColorScheme.Dark), "trigger-links-dark.png");

        CollectionAssert.AreEqual(none, Draw(null, ColorScheme.Default));
        CollectionAssert.AreEqual(none, Draw([hidden, open], ColorScheme.Default, preview: true), "The view of a camera has no overlays.");

        Vector3 lineColor = TriggerLinkRenderer.Brighten(ColorScheme.Default.ColorTrigger);
        Assert.IsTrue(Difference(links, Vector3.Lerp(open.From, open.To, 0.5f), lineColor) < 0.02f, "The line in the open.");

        Vector3 behindPillar = Vector3.Lerp(hidden.From, hidden.To, 0.5f);
        float faint = Difference(links, behindPillar, lineColor);
        Assert.IsTrue(faint > 0.1f, $"The line behind the pillar is not solid: {faint}.");
        Assert.IsTrue(Difference(none, behindPillar, lineColor) > faint + 0.1f, "It is seen all the same.");

        Assert.IsTrue(WidthNear(links, hidden.To, lineColor) >= 7, "The head.");
        Assert.IsTrue(WidthNear(links, Vector3.Lerp(hidden.From, hidden.To, 0.8f), lineColor) is >= 1 and <= 4, "The line is thin.");
        AssertNoValidationErrors(device);

        Vector3 InRoom(float x, float y, float z)
            => room.WorldPos + new Vector3(x * Level.SectorSizeUnit, y, z * Level.SectorSizeUnit);

        byte[] Draw(IReadOnlyList<TriggerLink>? shown, ColorScheme scheme, bool preview = false)
        {
            var scene = new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, room,
                SectorRegion.Empty, SectorSelection.None.Bounds, ArrowType.EntireFace, new SectorColoringInfo(scheme), false, false, false, false, false, false, false,
                false, false, false, false, EditorMode.Geometry, 1.5f / 1024.0f, volumeColor: scheme.ColorTrigger, cameraPreview: preview, triggerLinks: shown);

            renderer.InvalidateAllRooms();
            return surface.Draw(scheme.Color3DBackground, commands => renderer.RenderFrame(commands, scene, [room]));
        }

        (int X, int Y) PixelAt(Vector3 position)
        {
            Vector4 clip = Vector4.Transform(position, projection);
            return ((int)((clip.X / clip.W + 1.0f) * 0.5f * ImageSize), (int)((1.0f - clip.Y / clip.W) * 0.5f * ImageSize));
        }

        // How far the nearest color round a place is from a color.
        float Difference(byte[] pixels, Vector3 position, Vector3 color)
        {
            (int x, int y) = PixelAt(position);
            float least = float.MaxValue;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                    least = MathF.Min(least, Vector3.Distance(ColorAt(pixels, x + dx, y + dy), color));
            }

            return least;
        }

        // The largest height of a color in the pixels left of a place, across a line that goes to the right.
        int WidthNear(byte[] pixels, Vector3 position, Vector3 color)
        {
            (int x, int y) = PixelAt(position);

            return Enumerable.Range(x - 20, 21).Max(column => Enumerable.Range(y - 12, 25).Count(row => Vector3.Distance(ColorAt(pixels, column, row), color) < 0.02f));
        }
    }

    private static Vector3 ColorAt(byte[] pixels, int x, int y)
    {
        int offset = (y * ImageSize + x) * 4;
        return new Vector3(pixels[offset + 2], pixels[offset + 1], pixels[offset]) / 255.0f;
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
