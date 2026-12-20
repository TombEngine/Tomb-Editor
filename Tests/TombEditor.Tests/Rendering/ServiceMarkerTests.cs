using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Tests.Rendering;

[TestClass]
public sealed class ServiceMarkerTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(true, false)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void SolidMarkerPixelsMatchPickBounds(bool light, bool rotated)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        const int size = 129;
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        PositionBasedObjectInstance marker = light
            ? new LightInstance(LightType.Point)
            : new FlybyCameraInstance { RotationY = rotated ? 45.0f : 0.0f };
        marker.Position = room.GetLocalCenter();
        room.AddObject(level, marker);
        var eye = marker.WorldPosition - Vector3.UnitZ * 1000.0f;
        var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(
            2.0f * MathF.Atan(0.5f), 1.0f, 1.0f, 5000.0f);

        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var renderer = new ServiceObjectRenderer(device);
            using var surface = new OffscreenSurface(device, size, size);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, true, false, false, Vector4.One));

            Check(64, 64, true);
            Check(79, 79, !light);
            Check(85, 64, rotated);
            Check(88, 64, false);

            void Check(int x, int y, bool expected)
            {
                var ray = Ray.GetPickRay(new Vector2(x + 0.5f, y + 0.5f), projection, size, size);
                Assert.AreEqual(expected, ServiceMarker.TryPick(ray, marker, out _));
                Assert.AreEqual(expected, BitConverter.ToUInt32(pixels, (y * size + x) * 4) != 0);
            }
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
