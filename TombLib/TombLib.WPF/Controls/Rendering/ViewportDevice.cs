using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Threading;
#if !VULKAN_ONLY
using TombLib.Rendering.Graphics.Backends.Dx11;
using TombLib.Rendering.Graphics.Backends.OpenGL;
#endif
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

    private static readonly Dictionary<string, Func<IRhiDevice>> s_backends = GetBackends();

    /// <summary>Graphics API names shared by the editor settings and the device factory.</summary>
    public static IReadOnlyList<object> Options { get; } = Array.AsReadOnly<object>([.. s_backends.Keys]);

    /// <summary>Use the default when a saved preference refers to an absent backend.</summary>
    public static string ResolvePreference(string preference) => s_backends.ContainsKey(preference) ? preference : "Vulkan";

    private static Dictionary<string, Func<IRhiDevice>> GetBackends()
    {
        var backends = new Dictionary<string, Func<IRhiDevice>>
        {
            ["Vulkan"] = static () => new VkDevice(WindowSystem.Win32)
        };

#if !VULKAN_ONLY
        if (IsInstalled("TombLib.Rendering.Graphics.OpenGL"))
            backends.Add("OpenGL", static () => new GLDevice());

        if (IsInstalled("TombLib.Rendering.Graphics.DX11"))
            backends.Add("DX11", static () => new Dx11Device());
#endif

        return backends;
    }

#if !VULKAN_ONLY
    private static bool IsInstalled(string assemblyName)
    {
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, assemblyName + ".dll")))
            return true;

        // Bundled assemblies have no individual file on disk.
        try
        {
            Assembly.Load(assemblyName);
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or BadImageFormatException)
        {
            return false;
        }
    }
#endif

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
        var failures = new List<Exception>();

        foreach (var (backend, create) in s_backends.OrderByDescending(pair => pair.Key == preferred))
        {
            try
            {
                return create();
            }
            catch (Exception ex)
            {
                failures.Add(ex);
                LogManager.GetCurrentClassLogger().Warn(ex, "Unable to initialize the {0} graphics device.", backend);
            }
        }

        throw new AggregateException("No graphics API could initialize the viewport.", failures);
    }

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
