using NLog;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using TombLib.Rendering.Graphics.Backends.Dx11;
using TombLib.Rendering.Graphics.Backends.OpenGL;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>Shares the command queue between viewports on the same WPF dispatcher.</summary>
public static class ViewportDevice
{
    [ThreadStatic]
    private static IRhiDevice? t_device;

    [ThreadStatic]
    private static string? t_preference;

    /// <summary>Graphics API names shared by the editor settings and the device factory.</summary>
    public static IReadOnlyList<object> Options { get; } = Array.AsReadOnly<object>(["Vulkan", "OpenGL", "DX11"]);

    /// <summary>Sets the preferred API before any viewport on this dispatcher is created.</summary>
    public static void Configure(string preference) => t_preference = preference;

    /// <summary>The device used by live viewports, independent of pending preferences.</summary>
    public static string TitleSuffix => t_device?.Capabilities.Backend switch
    {
        RhiBackendKind.Vulkan => " [Vulkan]",
        RhiBackendKind.OpenGL => " [OpenGL]",
        RhiBackendKind.DirectX11 => " [DX11]",
        _ => string.Empty
    };

    private static IRhiDevice CreateDevice()
    {
        string preferred = Environment.GetEnvironmentVariable("TOMBEDITOR_RHI")?.Trim().ToLowerInvariant() switch
        {
            "vulkan" or "vk" => "Vulkan",
            "opengl" or "gl" => "OpenGL",
            "dx11" or "d3d11" => "DX11",
            _ => t_preference ?? "Vulkan"
        };
        string[] order = preferred switch
        {
            "OpenGL" => ["OpenGL", "Vulkan", "DX11"],
            "DX11" => ["DX11", "Vulkan", "OpenGL"],
            _ => ["Vulkan", "OpenGL", "DX11"]
        };
        var failures = new List<Exception>();

        foreach (string backend in order)
        {
            try
            {
                return backend switch
                {
                    "OpenGL" => CreateOpenGL(),
                    "DX11" => CreateDirectX11(),
                    _ => new VkDevice(WindowSystem.Win32)
                };
            }
            catch (Exception ex)
            {
                failures.Add(ex);
                LogManager.GetCurrentClassLogger().Warn(ex, "Unable to initialize the {0} graphics device.", backend);
            }
        }
        throw new AggregateException("No graphics API could initialize the viewport.", failures);
    }

    // Keep optional assemblies out of the JIT compilation of the Vulkan path.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IRhiDevice CreateOpenGL() => new GLDevice();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IRhiDevice CreateDirectX11() => new Dx11Device();

    internal static IRhiDevice Get(Dispatcher dispatcher)
    {
        dispatcher.VerifyAccess();

        if (t_device is null)
        {
            t_device = CreateDevice();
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
