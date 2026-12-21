using System;
using System.Runtime.InteropServices;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Graphics.Backends.OpenGL;

// Swapchain management for the OpenGL backend. A "swapchain" here is just a
// per-HWND WGL surface -- OpenGL renders into the WGL context's default
// framebuffer (FBO 0) and Present is wglSwapBuffers.
public unsafe sealed partial class GLDevice
{
    public SwapchainHandle CreateSwapchain(in SwapchainDesc desc)
    {
        // The bootstrap context was made current on a hidden window's DC.
        // Re-bind it to the real Panel3D HWND's DC -- the GL context itself
        // stays, only the target surface changes.
        IntPtr realHdc = GetDC(desc.WindowHandle);
        if (realHdc == IntPtr.Zero)
            throw new InvalidOperationException("GetDC failed for swapchain HWND");

        try
        {
            // A reloaded WPF host can reuse an HWND. Win32 only accepts SetPixelFormat once.
            if (GetPixelFormat(realHdc) == 0)
            {
                var format = new PIXELFORMATDESCRIPTOR
                {
                    nSize = (ushort)Marshal.SizeOf<PIXELFORMATDESCRIPTOR>(),
                    nVersion = 1,
                    dwFlags = PFD_DRAW_TO_WINDOW | PFD_SUPPORT_OPENGL | PFD_DOUBLEBUFFER,
                    iPixelType = PFD_TYPE_RGBA,
                    cColorBits = 32,
                    cDepthBits = 24,
                    cStencilBits = 8
                };

                int index = ChoosePixelFormat(realHdc, ref format);

                if (index == 0 || !SetPixelFormat(realHdc, index, ref format))
                    throw new InvalidOperationException("Cannot configure the OpenGL window pixel format.");
            }

            if (!WglMakeCurrent(realHdc, Hglrc))
                throw new InvalidOperationException("Cannot activate the OpenGL surface.");

            SetSwapInterval(desc.VSync ? 1 : 0);
        }
        catch
        {
            WglMakeCurrent(Hdc, Hglrc);
            ReleaseDC(desc.WindowHandle, realHdc);
            throw;
        }
        var swapchain = new GLSwapchainRes
        {
            Hwnd        = desc.WindowHandle,
            Hdc         = realHdc,
            Width       = desc.Width,
            Height      = desc.Height,
            ColorFormat = desc.ColorFormat,
            DepthFormat = desc.DepthFormat,
            VSync       = desc.VSync,
        };
        uint id = AllocHandle();
        Swapchains[id] = swapchain;
        return new SwapchainHandle(id);
    }

    public void ResizeSwapchain(SwapchainHandle handle, int width, int height)
    {
        // GL needs no explicit resize of the default framebuffer -- it follows
        // the window automatically. Just record the new size for the viewport
        // calculation in BeginPass.
        var swapchain = Swapchains[handle.Id];
        swapchain.Width  = width;
        swapchain.Height = height;
    }

    public void Destroy(SwapchainHandle handle)
    {
        if (!Swapchains.Remove(handle.Id, out var swapchain))
            return;
        WglMakeCurrent(Hdc, Hglrc);

        if (swapchain.Hdc != IntPtr.Zero && swapchain.Hwnd != IntPtr.Zero)
            ReleaseDC(swapchain.Hwnd, swapchain.Hdc);
    }

    public void Present(SwapchainHandle handle)
    {
        var swapchain = Swapchains[handle.Id];
        if (!SwapBuffers(swapchain.Hdc))
            throw new InvalidOperationException("OpenGL presentation failed.");
    }

    private void SetSwapInterval(int interval)
    {
        IntPtr swapIntervalAddr = WglGetProcAddress("wglSwapIntervalEXT");
        if (swapIntervalAddr == IntPtr.Zero)
            return;
        var swapInterval = Marshal.GetDelegateForFunctionPointer<WglSwapIntervalEXTDelegate>(swapIntervalAddr);
        swapInterval(interval);
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate bool WglSwapIntervalEXTDelegate(int interval);
}
