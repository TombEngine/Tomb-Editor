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
    public void IconsFadeAsCameraApproaches()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Enable Vulkan validation to run the rendering test.");

        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var camera = new CameraInstance { Position = room.GetLocalCenter() };
        room.AddObject(level, camera);

        using var device = new VkDevice(WindowSystem.Headless);
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, 129, 129);

        int Brightness(float distance)
        {
            var eye = camera.WorldPosition - Vector3.UnitZ * distance;
            var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreateOrthographicLeftHanded(512, 512, 1, 5000);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, false, true, false, Vector4.One));
            int green = 0;

            for (int i = 1; i < pixels.Length; i += 4)
                green += pixels[i];

            return green;
        }

        int far = Brightness(1000.0f);
        int near = Brightness(128.0f);
        Assert.AreEqual(far, Brightness(512.0f));
        Assert.IsTrue(near > 0 && near < far);
        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(LightType.Point)]
    [DataRow(LightType.Spot)]
    public void DynamicShadowIndicatorOnlyDarkensEligibleTombEngineLightIcons(LightType type)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Enable Vulkan validation to run the rendering test.");

        const int size = 129;
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var light = new LightInstance(type) { Position = room.GetLocalCenter() };
        room.AddObject(level, light);
        var eye = light.WorldPosition - Vector3.UnitZ * 1000.0f;
        var projection = Matrix4x4.CreateTranslation(-eye) * Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(
            2.0f * MathF.Atan(0.5f), 1.0f, 1.0f, 5000.0f);

        using var device = new VkDevice(WindowSystem.Headless);
        using var renderer = new ServiceObjectRenderer(device);
        using var surface = new OffscreenSurface(device, size, size);

        byte[] Draw(TRVersion.Game game, bool shadows)
        {
            level.Settings.GameVersion = game;
            light.CastDynamicShadows = shadows;
            return surface.Draw(Vector4.One, commands => renderer.Render(commands, [room], level, projection,
                eye, null, Vector4.One, true, true, true, false, true, false, Vector4.One));
        }

        var plain = Draw(TRVersion.Game.TombEngine, false);
        CollectionAssert.AreEqual(plain, Draw(TRVersion.Game.TR4, true));
        var shaded = Draw(TRVersion.Game.TombEngine, true);
        int darker = 0;

        for (int i = 0; i < plain.Length; i += 4)
        {
            if (shaded[i] < plain[i])
                darker++;
        }

        Assert.IsTrue(darker > 0);

        light.Type = LightType.FogBulb;
        CollectionAssert.AreEqual(Draw(TRVersion.Game.TombEngine, false), Draw(TRVersion.Game.TombEngine, true));
        Assert.AreEqual(0, device.ValidationErrorCount);
    }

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
