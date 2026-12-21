using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.EXT;
using Silk.NET.Vulkan.Extensions.KHR;
using System;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

/// <summary>Window system used by all swapchains on a device.</summary>
public enum WindowSystem
{
    Win32,
    Wayland,
    Xlib,
    Metal,
    Headless
}

public unsafe sealed partial class VkDevice
{
    private readonly WindowSystem _windowSystem;

    private static void ValidateWindowSystem(WindowSystem windowSystem)
    {
        bool supported = windowSystem switch
        {
            WindowSystem.Headless => true,
            WindowSystem.Win32 => OperatingSystem.IsWindows(),
            WindowSystem.Xlib or WindowSystem.Wayland => OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD(),
            WindowSystem.Metal => OperatingSystem.IsMacOS(),
            _ => throw new ArgumentOutOfRangeException(nameof(windowSystem))
        };

        if (!supported)
            throw new PlatformNotSupportedException($"Vulkan cannot create a {windowSystem} surface on this platform.");
    }

    private string SurfaceExtension => _windowSystem switch
    {
        WindowSystem.Win32 => KhrWin32Surface.ExtensionName,
        WindowSystem.Wayland => KhrWaylandSurface.ExtensionName,
        WindowSystem.Xlib => KhrXlibSurface.ExtensionName,
        WindowSystem.Metal => ExtMetalSurface.ExtensionName,
        _ => throw new ArgumentOutOfRangeException(nameof(_windowSystem))
    };

    private SurfaceKHR CreateSurface(in SwapchainDesc desc)
    {
        if (_windowSystem == WindowSystem.Headless)
            throw new NotSupportedException("A headless device cannot present to a window.");

        ArgumentOutOfRangeException.ThrowIfZero(desc.WindowHandle);

        if (_windowSystem != WindowSystem.Metal)
            ArgumentOutOfRangeException.ThrowIfZero(desc.DisplayHandle);

        Result result;
        SurfaceKHR surface;

        switch (_windowSystem)
        {
            case WindowSystem.Win32:
            {
                if (!Api.TryGetInstanceExtension(Instance, out KhrWin32Surface extension))
                    throw new NotSupportedException(SurfaceExtension);

                using (extension)
                {
                    var info = new Win32SurfaceCreateInfoKHR
                    {
                        SType = StructureType.Win32SurfaceCreateInfoKhr,
                        Hwnd = desc.WindowHandle,
                        Hinstance = desc.DisplayHandle
                    };
                    result = extension.CreateWin32Surface(Instance, in info, null, out surface);
                }

                break;
            }
            case WindowSystem.Wayland:
            {
                if (!Api.TryGetInstanceExtension(Instance, out KhrWaylandSurface extension))
                    throw new NotSupportedException(SurfaceExtension);

                using (extension)
                {
                    var info = new WaylandSurfaceCreateInfoKHR
                    {
                        SType = StructureType.WaylandSurfaceCreateInfoKhr,
                        Surface = (nint*)desc.WindowHandle,
                        Display = (nint*)desc.DisplayHandle
                    };
                    result = extension.CreateWaylandSurface(Instance, in info, null, out surface);
                }

                break;
            }
            case WindowSystem.Xlib:
            {
                if (!Api.TryGetInstanceExtension(Instance, out KhrXlibSurface extension))
                    throw new NotSupportedException(SurfaceExtension);

                using (extension)
                {
                    var info = new XlibSurfaceCreateInfoKHR
                    {
                        SType = StructureType.XlibSurfaceCreateInfoKhr,
                        Window = desc.WindowHandle,
                        Dpy = (nint*)desc.DisplayHandle
                    };
                    result = extension.CreateXlibSurface(Instance, in info, null, out surface);
                }

                break;
            }
            case WindowSystem.Metal:
            {
                if (!Api.TryGetInstanceExtension(Instance, out ExtMetalSurface extension))
                    throw new NotSupportedException(SurfaceExtension);

                using (extension)
                {
                    var info = new MetalSurfaceCreateInfoEXT
                    {
                        SType = StructureType.MetalSurfaceCreateInfoExt,
                        PLayer = (nint*)desc.WindowHandle
                    };
                    result = extension.CreateMetalSurface(Instance, in info, null, out surface);
                }

                break;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(_windowSystem));
        }

        if (result != Result.Success)
            throw new InvalidOperationException($"{SurfaceExtension} creation failed: {result}");

        return surface;
    }
}
