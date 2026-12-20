using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Graphics.Tests.Rhi;

[TestClass]
public sealed class MetalSurfaceTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    [TestCategory("Metal")]
    public void PresentsAndResizesAnAppleMetalLayer()
    {
        if (!OperatingSystem.IsMacOS() || Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on macOS with MoltenVK.");

        var framework = NativeLibrary.Load("/System/Library/Frameworks/QuartzCore.framework/QuartzCore");
        var pool = Send(GetClass("NSAutoreleasePool"), Selector("new"));

        try
        {
            var layer = Send(GetClass("CAMetalLayer"), Selector("layer"));
            Assert.AreNotEqual(IntPtr.Zero, layer);
            var setSize = Selector("setDrawableSize:");
            SetDrawableSize(layer, setSize, new NativeSize(128, 96));
            var device = new VkDevice(WindowSystem.Metal);

            using (device)
            {
                Assert.IsTrue(device.ValidationEnabled);
                using var surface = new RenderSurface(device, new SwapchainDesc(layer, IntPtr.Zero, 128, 96,
                    Format.B8G8R8A8_UNorm, Format.D24_UNorm_S8_UInt));
                int frames = 0;
                surface.Draw(Vector4.UnitX, _ => frames++);
                Assert.AreEqual(1, frames);

                SetDrawableSize(layer, setSize, new NativeSize(192, 128));
                surface.Resize(192, 128);
                surface.Draw(Vector4.UnitY, _ => frames++);
                Assert.AreEqual(2, frames);
            }

            Assert.AreEqual(0, device.ValidationErrorCount);
        }
        finally
        {
            Drain(pool, Selector("drain"));
            NativeLibrary.Free(framework);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativeSize(double Width, double Height);

    private const string ObjectiveC = "/usr/lib/libobjc.A.dylib";

    [DllImport(ObjectiveC, EntryPoint = "objc_getClass")]
    private static extern IntPtr GetClass(string name);

    [DllImport(ObjectiveC, EntryPoint = "sel_registerName")]
    private static extern IntPtr Selector(string name);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern void SetDrawableSize(IntPtr receiver, IntPtr selector, NativeSize size);

    [DllImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static extern void Drain(IntPtr receiver, IntPtr selector);
}
