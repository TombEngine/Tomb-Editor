using System.Numerics;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Wad;

namespace TombLib.Rendering.Graphics.Tests.Preview;

[TestClass]
public sealed class WadObjectPreviewRendererTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void EngineMoveablesProduceVisiblePixelsWithoutAWindow()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Wads", "TombEngine.wad2");
        var wad = Wad2Loader.LoadFromFile(path, withSounds: false);
        Assert.IsTrue(wad.Moveables.Count > 0);
        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 128, 128);
            var pixels = new byte[128 * 128 * 4];

            foreach (var item in wad.Moveables.Values)
            {
                var camera = renderer.CreateCamera(item, 50.0f);
                Assert.IsNotNull(camera, $"Missing bounds for moveable {item.Id.TypeId}.");
                var projection = camera.GetViewProjectionMatrix(128, 128);
                surface.Draw(Vector4.Zero, commands => renderer.Render(commands, item, projection), pixels);
                Assert.IsTrue(pixels.AsSpan().ContainsAnyExcept((byte)0), $"Empty preview for moveable {item.Id.TypeId}.");
            }
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
