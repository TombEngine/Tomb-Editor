using System.Reflection;
using System.Runtime.InteropServices;
using Silk.NET.Core.Contexts;
using Silk.NET.Vulkan;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using BufferDesc = TombLib.Rendering.Graphics.Rhi.BufferDesc;

namespace TombLib.Rendering.Graphics.Tests.Rhi;

/// <summary>
/// A graphics device that the driver took away (<see cref="VkDevice"/>): the wait before a release and the release itself still work, so that a window with a lost device can close.
/// </summary>
[TestClass]
public sealed class LostDeviceTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(true)]
    [DataRow(false)]
    public void ALostDeviceWithRecordedUploadsIsReleased(bool waitFirst)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with the validation layer installed.");

        var device = new VkDevice(WindowSystem.Headless);

        device.CreateBuffer(new BufferDesc(16, BufferUsage.Immutable, BufferBindFlags.Vertex), new byte[16]);
        LoseDevice(device);

        if (waitFirst)
            device.WaitIdle();

        device.Dispose();
        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    // Every submission fails from here on, as it does after a reset of the driver.
    private static void LoseDevice(VkDevice device)
    {
        FieldInfo field = typeof(VkDevice).GetField(nameof(VkDevice.Api), BindingFlags.Instance | BindingFlags.NonPublic)!;

        field.SetValue(device, new Vk(new LostDeviceContext(device.Api.Context)));
    }

    private sealed class LostDeviceContext(INativeContext context) : INativeContext
    {
        private delegate Result QueueSubmit(nint queue, uint count, nint submits, ulong fence);

        // The field keeps the delegate alive for the native calls.
        private static readonly QueueSubmit s_submit = static (_, _, _, _) => Result.ErrorDeviceLost;

        public nint GetProcAddress(string proc, int? slot = null)
            => proc == "vkQueueSubmit" ? Marshal.GetFunctionPointerForDelegate(s_submit) : context.GetProcAddress(proc, slot);

        public bool TryGetProcAddress(string proc, out nint addr, int? slot = null)
        {
            addr = proc == "vkQueueSubmit" ? GetProcAddress(proc, slot) : 0;

            return addr != 0 || context.TryGetProcAddress(proc, out addr, slot);
        }

        public void Dispose()
            => context.Dispose();
    }
}
