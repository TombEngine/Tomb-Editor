using System.Numerics;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;

namespace TombLib.Rendering.Graphics.Tests.Preview;

[TestClass]
public sealed class LinePrimitiveRendererTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void SphereGuidesIncludeInteriorEdgesAndPreserveTheProjectedRadius()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        using var device = new VkDevice(WindowSystem.Headless);
        using var lines = new LinePrimitiveRenderer(device);
        using var surface = new OffscreenSurface(device, 257, 257);
        var projection = Matrix4x4.CreateOrthographicLeftHanded(257, 257, 1, 512);

        foreach (var sphere in new[] { UnitSphere.LightMarker, UnitSphere.Range, UnitSphere.MeshBounds })
        {
            lines.Begin();
            lines.AddWireSphere(new Vector3(0, 0, 256), 100.0f, sphere, uint.MaxValue);
            var pixels = surface.Draw(Vector4.Zero, commands => lines.Flush(commands, projection));
            int extent = 0;
            bool interior = false;

            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i] == 0)
                    continue;

                int x = Math.Abs(i / 4 % 257 - 128);
                int y = Math.Abs(i / 4 / 257 - 128);
                int squared = x * x + y * y;
                extent = Math.Max(extent, squared);
                interior |= x > 12 && y > 12 && squared < 80 * 80;
            }

            Assert.IsTrue(interior);
            Assert.AreEqual(100.0, Math.Sqrt(extent), 1.0);
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
