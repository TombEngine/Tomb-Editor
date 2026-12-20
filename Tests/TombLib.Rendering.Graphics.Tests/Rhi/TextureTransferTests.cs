using System.Numerics;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Graphics.Tests.Rhi;

[TestClass]
public class TextureTransferTests
{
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
