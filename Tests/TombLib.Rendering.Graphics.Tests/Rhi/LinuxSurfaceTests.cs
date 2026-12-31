using System.Runtime.InteropServices;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Tests.Infrastructure;

namespace TombLib.Rendering.Graphics.Tests.Rhi;

[TestClass]
[TestCategory("Vulkan")]
public sealed class LinuxSurfaceTests
{
    [TestMethod]
    public void PresentsAndResizesAnX11Window()
    {
        RequireDisplay("DISPLAY");
        var display = XOpenDisplay(IntPtr.Zero);
        Assert.AreNotEqual(IntPtr.Zero, display);
        IntPtr window = IntPtr.Zero;

        try
        {
            window = XCreateSimpleWindow(display, XDefaultRootWindow(display), 0, 0, 128, 96, 0, 0, 0);
            XSync(display, 0);

            NativeSurfaceCheck.Verify(WindowSystem.Xlib, window, display, (width, height) =>
            {
                XResizeWindow(display, window, (uint)width, (uint)height);
                XSync(display, 0);
            });
        }
        finally
        {
            if (window != IntPtr.Zero)
                XDestroyWindow(display, window);

            XCloseDisplay(display);
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    [Timeout(15000)]
    public void PresentsAndResizesAWaylandSurface(bool mapped)
    {
        RequireDisplay("WAYLAND_DISPLAY");

        if (Environment.GetEnvironmentVariable("TOMBEDITOR_TEST_WAYLAND") != "1")
            Assert.Inconclusive("Build the Wayland surface helper and set TOMBEDITOR_TEST_WAYLAND=1.");

        var display = Connect(IntPtr.Zero);
        Assert.AreNotEqual(IntPtr.Zero, display);
        IntPtr surface = IntPtr.Zero;

        try
        {
            surface = CreateSurface(display, mapped ? 1 : 0);
            // The Wayland swapchain specifies its own extent.
            NativeSurfaceCheck.Verify(WindowSystem.Wayland, surface, display, (_, _) => { });
        }
        finally
        {
            if (surface != IntPtr.Zero)
                DestroySurface(surface);

            Disconnect(display);
        }
    }

    private static void RequireDisplay(string variable)
    {
        if (!OperatingSystem.IsLinux() || Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1" ||
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable)))
        {
            Assert.Inconclusive($"Run on Linux with TOMBEDITOR_VK_VALIDATION=1 and {variable} set.");
        }
    }

    private const string Xlib = "libX11.so.6";

    [DllImport(Xlib)]
    private static extern IntPtr XOpenDisplay(IntPtr name);

    [DllImport(Xlib)]
    private static extern IntPtr XDefaultRootWindow(IntPtr display);

    [DllImport(Xlib)]
    private static extern IntPtr XCreateSimpleWindow(IntPtr display, IntPtr parent, int x, int y, uint width, uint height,
        uint border, nuint borderColor, nuint background);

    [DllImport(Xlib)]
    private static extern int XResizeWindow(IntPtr display, IntPtr window, uint width, uint height);

    [DllImport(Xlib)]
    private static extern int XSync(IntPtr display, int discard);

    [DllImport(Xlib)]
    private static extern int XDestroyWindow(IntPtr display, IntPtr window);

    [DllImport(Xlib)]
    private static extern int XCloseDisplay(IntPtr display);

    [DllImport("libwayland-client.so.0", EntryPoint = "wl_display_connect")]
    private static extern IntPtr Connect(IntPtr name);

    [DllImport("libwayland-client.so.0", EntryPoint = "wl_display_disconnect")]
    private static extern void Disconnect(IntPtr display);

    [DllImport("te_wayland", EntryPoint = "create_surface")]
    private static extern IntPtr CreateSurface(IntPtr display, int mapped);

    [DllImport("te_wayland", EntryPoint = "destroy_surface")]
    private static extern void DestroySurface(IntPtr surface);
}
