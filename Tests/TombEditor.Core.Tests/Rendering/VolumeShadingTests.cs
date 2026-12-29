using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>The sides of a box volume differ in brightness, so its shape can be seen through the handles.</summary>
[TestClass]
public sealed class VolumeShadingTests
{
    private const int ImageSize = 64;

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void NeighboringSidesOfABoxDifferInBrightness()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        Room room = level.Rooms[0];

        // Far above the room, with nothing behind it.
        var box = new BoxVolumeInstance { Position = new Vector3(0.0f, 60000.0f, 0.0f), Size = new Vector3(2048.0f) };
        room.AddObject(level, box);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        int Brightness(Vector3 side)
        {
            Vector3 target = room.WorldPos + box.Position;
            Vector3 eye = target + (Vector3.TransformNormal(side, box.RotationMatrix) * 4096.0f);
            Vector3 up = Vector3.TransformNormal(side.Y == 0.0f ? Vector3.UnitY : Vector3.UnitZ, box.RotationMatrix);
            var camera = new FreeCamera(eye, 0.0f, 0.0f, -1.57f, 1.57f, 1.0f);
            var projection = Matrix4x4.CreateLookAtLeftHanded(eye, target, up) * Matrix4x4.CreateOrthographicLeftHanded(1024.0f, 1024.0f, 1.0f, 8192.0f);
            var colors = new SectorColoringInfo(ColorScheme.Default);
            var scene = new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, room, default, default, default, colors,
                false, false, false, false, false, false, false, false, false, false, false, EditorMode.Geometry, 16.0f, showVolumes: true, volumeColor: Vector4.One);
            byte[] pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));

            // Away from the middle, where the icon of the volume is.
            return pixels[((ImageSize * 8) + 8) * 4];
        }

        foreach (float turn in new[] { 0.0f, 35.0f })
        {
            box.RotationY = turn;

            int top = Brightness(Vector3.UnitY), bottom = Brightness(-Vector3.UnitY);
            int x = Brightness(Vector3.UnitX), z = Brightness(Vector3.UnitZ);

            Assert.IsTrue(top > x && x > z && z > bottom && bottom > 0, $"Top {top}, X {x}, Z {z}, bottom {bottom}.");
            Assert.AreEqual(x, Brightness(-Vector3.UnitX));
            Assert.AreEqual(z, Brightness(-Vector3.UnitZ));
        }
    }
}
