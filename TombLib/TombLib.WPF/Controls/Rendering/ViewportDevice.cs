using System;
using System.Windows.Threading;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>Shares the command queue between viewports, previews and offscreen pictures on the same WPF dispatcher.</summary>
public static class ViewportDevice
{
    [ThreadStatic]
    private static IRhiDevice? t_device;

    /// <summary>Gets the graphics device of the thread of a dispatcher, which the dispatcher disposes when it shuts down.</summary>
    /// <param name="dispatcher">The dispatcher of the calling thread.</param>
    /// <returns>The device, created on the first call of the thread.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the thread of the dispatcher.</exception>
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
