using System;
using System.Windows.Threading;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>Shares the command queue between viewports on the same WPF dispatcher.</summary>
internal static class ViewportDevice
{
    [ThreadStatic]
    private static IRhiDevice? t_device;

    public static IRhiDevice Get(Dispatcher dispatcher)
    {
        dispatcher.VerifyAccess();

        if (t_device is null)
        {
            t_device = new VkDevice(WindowSystem.Win32);
            dispatcher.ShutdownFinished += OnShutdown;
        }

        return t_device;
    }

    private static void OnShutdown(object? sender, EventArgs e)
    {
        t_device?.Dispose();
        t_device = null;
    }
}
