using System.Numerics;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Rendering.Graphics.Tests.Infrastructure;

internal static class NativeSurfaceCheck
{
    internal static void Verify(WindowSystem system, IntPtr window, IntPtr display, Action<int, int> resize)
    {
        Assert.AreNotEqual(IntPtr.Zero, window);
        var device = new VkDevice(system);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new RenderSurface(device, new SwapchainDesc(window, display, 128, 96,
                Format.B8G8R8A8_UNorm, Format.D24_UNorm_S8_UInt, samples: device.SampleCount));
            var sprite = new WadTexture(ImageC.Red);
            int frames = 0;

            void Draw(ICommandList commands)
            {
                renderer.RenderSprite(commands, sprite, surface.Width, surface.Height);
                frames++;
            }

            surface.Draw(Vector4.UnitX, Draw);
            Assert.AreEqual(1, frames);

            surface.Resize(0, 0);
            surface.Draw(Vector4.Zero, Draw);
            Assert.AreEqual(1, frames);

            resize(192, 128);
            surface.Resize(192, 128);
            surface.Draw(Vector4.UnitY, Draw);
            Assert.AreEqual(2, frames);
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
