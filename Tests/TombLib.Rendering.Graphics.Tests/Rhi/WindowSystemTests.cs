using Silk.NET.Vulkan;
using TombLib.Rendering.Graphics.Backends.Vulkan;

namespace TombLib.Rendering.Graphics.Tests.Rhi;

[TestClass]
public sealed class WindowSystemTests
{
    [TestMethod]
    public void SurfaceSelectionPreservesDisplayValuesAcrossMonitorFormatChanges()
    {
        var wide = new SurfaceFormatKHR(Format.B8G8R8A8Unorm, ColorSpaceKHR.SpaceDisplayP3NonlinearExt);
        var encoded = new SurfaceFormatKHR(Format.B8G8R8A8Srgb, ColorSpaceKHR.SpaceSrgbNonlinearKhr);
        var rgba = new SurfaceFormatKHR(Format.R8G8B8A8Unorm, ColorSpaceKHR.SpaceSrgbNonlinearKhr);
        var bgra = new SurfaceFormatKHR(Format.B8G8R8A8Unorm, ColorSpaceKHR.SpaceSrgbNonlinearKhr);

        Assert.AreEqual(bgra, VkDevice.SelectSurfaceFormat([wide, encoded, rgba, bgra], bgra.Format));
        Assert.AreEqual(rgba, VkDevice.SelectSurfaceFormat([wide, encoded, rgba], bgra.Format));
        Assert.AreEqual(bgra, VkDevice.SelectSurfaceFormat([encoded, bgra], rgba.Format));
        Assert.AreEqual(encoded, VkDevice.SelectSurfaceFormat([encoded], bgra.Format));
        Assert.ThrowsException<InvalidOperationException>(() => VkDevice.SelectSurfaceFormat([], bgra.Format));
    }

    [TestMethod]
    public void ForeignWindowSystemsAreRejectedBeforeLoadingVulkan()
    {
        if (!OperatingSystem.IsWindows())
            Assert.ThrowsException<PlatformNotSupportedException>(() => new VkDevice(WindowSystem.Win32));

        if (!OperatingSystem.IsMacOS())
            Assert.ThrowsException<PlatformNotSupportedException>(() => new VkDevice(WindowSystem.Metal));

        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsFreeBSD())
        {
            Assert.ThrowsException<PlatformNotSupportedException>(() => new VkDevice(WindowSystem.Xlib));
            Assert.ThrowsException<PlatformNotSupportedException>(() => new VkDevice(WindowSystem.Wayland));
        }

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new VkDevice((WindowSystem)(-1)));
    }
}
