using TombLib.Rendering.Graphics.Backends.Vulkan;

namespace TombLib.Rendering.Graphics.Tests.Rhi;

[TestClass]
public sealed class WindowSystemTests
{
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
