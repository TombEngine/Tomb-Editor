using System.Numerics;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Rendering.Graphics.Tests.Rhi;

[TestClass]
public class TextureTransferTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void LargeSpriteBatchesPreserveBindingsAcrossPoolBoundariesAndFrames()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 8, 8, antialias: false);
            var green = ImageC.CreateNew(1, 1);
            green.SetPixel(0, 0, 0, 255, 0, 255);
            WadTexture[] sprites = [new(ImageC.Red), new(green)];

            foreach (var sprite in sprites)
                renderer.PrepareSprite(sprite);

            const int count = 1100;
            const int stride = 8 * 8 * 4;
            var pixels = new byte[count * stride];

            for (int batch = 0; batch < 3; batch++)
            {
                surface.DrawBatch(Vector4.Zero, count, (commands, index) =>
                {
                    int slot = (index + batch) % 2;
                    // Only the middle batch reuses two views. The others span multiple pools.
                    renderer.RenderSprite(commands, sprites[slot], 8, 8, batch == 1 ? slot : index);
                }, pixels);

                for (int i = 0; i < count; i++)
                {
                    uint expected = (i + batch) % 2 == 0 ? 0xFFFF0000u : 0xFF00FF00u;
                    Assert.AreEqual(expected, BitConverter.ToUInt32(pixels, i * stride + (4 * 8 + 4) * 4));
                }
            }
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void InterruptedBatchDoesNotPublishIncompleteTimingOrPoisonReadback()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var device = new VkDevice(WindowSystem.Headless) { MeasureGpuTime = true };

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var surface = new OffscreenSurface(device, 32, 32);
            var pixels = new byte[32 * 32 * 4 * 3];
            Assert.ThrowsException<OperationCanceledException>(() => surface.DrawBatch(Vector4.Zero, 3, (_, index) =>
            {
                if (index == 1)
                    throw new OperationCanceledException();
            }, pixels));
            Assert.IsNull(device.LastGpuPassMilliseconds);

            surface.DrawBatch(Vector4.One, 3, (_, _) => { }, pixels);
            Assert.IsTrue(pixels.All(value => value == 255));
            Assert.AreEqual(device.SupportsGpuTiming, device.LastGpuPassMilliseconds is >= 0.0);
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void TextureUploadsSurviveInterruptedFramesAndPaddedRows()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with the validation layer installed.");

        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var surface = new OffscreenSurface(device, 32, 32);
            var description = new TextureDesc(TextureKind.Texture2D, 2, 2, Format.B8G8R8A8_UNorm, TextureBindFlags.ShaderResource);
            var target = device.CreateTexture(description, new byte[16]);
            var pixels = new byte[]
            {
                1, 2, 3, 4, 5, 6, 7, 8, 0, 0, 0, 0,
                9, 10, 11, 12, 13, 14, 15, 16
            };

            Assert.ThrowsException<OperationCanceledException>(() => surface.Draw(Vector4.Zero, _ =>
            {
                var large = new TextureDesc(TextureKind.Texture2D, 1024, 1024, Format.B8G8R8A8_UNorm, TextureBindFlags.ShaderResource);
                var scratch = device.CreateTexture(large, new byte[1024 * 1024 * 4]);
                device.Destroy(scratch);
                device.UpdateTexture(target, 0, 0, 0, 2, 2, 12, pixels);
                throw new OperationCanceledException();
            }));

            Array.Clear(pixels);
            var commands = device.BeginCommandList();
            var result = new byte[16];
            device.SubmitAndReadTexture(commands, target, result);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 }, result);
            device.Destroy(target);
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
