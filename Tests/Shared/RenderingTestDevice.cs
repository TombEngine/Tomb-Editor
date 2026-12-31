#if WINDOWS
using TombLib.Rendering.Graphics.Backends.Dx11;
using TombLib.Rendering.Graphics.Backends.OpenGL;
#endif
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;

namespace TestSupport;

internal static class RenderingTestDevice
{
    public static IRhiDevice CreateDevice()
    {
#if WINDOWS
        switch (Environment.GetEnvironmentVariable("TOMBEDITOR_RHI")?.Trim().ToLowerInvariant())
        {
            case "dx11":
                return new Dx11Device();
            case "opengl":
                return new GLDevice();
            case null or "" or "vulkan":
                break;
            default:
                Assert.Fail("Expected Vulkan, DX11 or OpenGL in TOMBEDITOR_RHI.");
                break;
        }
#endif
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with validation layers installed.");

        var device = new VkDevice(WindowSystem.Headless);
        if (!device.ValidationEnabled)
        {
            device.Dispose();
            Assert.Fail("The Vulkan validation layer is unavailable.");
        }

        return device;
    }

    public static void AssertNoValidationErrors(IRhiDevice device)
    {
        if (device is VkDevice vulkan)
            Assert.AreEqual(0, vulkan.ValidationErrorCount);
    }
}
