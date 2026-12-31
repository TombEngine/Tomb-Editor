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
            using var thumbnail = new OffscreenSurface(device, 32, 32);
            int frames = 0;

            void VerifyThumbnail()
            {
                var pixels = thumbnail.Draw(Vector4.UnitZ, commands => renderer.RenderSprite(commands, sprite, 32, 32));
                Assert.AreEqual(0xFFFF0000u, BitConverter.ToUInt32(pixels, (16 * 32 + 16) * 4));
                Assert.AreEqual(0x000000FFu, BitConverter.ToUInt32(pixels, 0));
            }

            void Draw(ICommandList commands)
            {
                renderer.RenderSprite(commands, sprite, surface.Width, surface.Height);
                frames++;
            }

            void PresentFrames()
            {
                // Reuse swapchain images and their presentation semaphores across frames.
                for (int i = 0; i < 6; i++)
                {
                    int previous = frames;
                    Assert.IsTrue(surface.Draw(i % 2 == 0 ? Vector4.UnitX : Vector4.UnitY, Draw));
                    Assert.AreEqual(previous + 1, frames);

                    if (i == 2)
                        VerifyThumbnail();
                }
            }

            PresentFrames();
            int beforeMinimize = frames;
            surface.Resize(0, 0);
            Assert.IsFalse(surface.Draw(Vector4.Zero, Draw));
            Assert.AreEqual(beforeMinimize, frames);
            VerifyThumbnail();

            int beforeResize = device.SwapchainCreationCount;
            resize(192, 128);
            surface.Resize(192, 128);
            PresentFrames();
            Assert.IsTrue(device.SwapchainCreationCount > beforeResize);

            resize(128, 96);
            surface.Resize(128, 96);
            PresentFrames();
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
