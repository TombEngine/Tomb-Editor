#nullable enable

using Assimp;
using Assimp.Configs;
using System;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace TombLib.GeometryIO;

internal static class AssimpRuntime
{
    static AssimpRuntime()
    {
        if (!OperatingSystem.IsLinux())
            return;

        // AssimpNet imports the unversioned development name. Runtime installations ship libdl.so.2.
        var assembly = typeof(AssimpContext).Assembly;

        if (AssemblyLoadContext.GetLoadContext(assembly) is { } context)
        {
            context.ResolvingUnmanagedDll += (source, name) =>
            {
                if (source == assembly && name == "libdl.so" && NativeLibrary.TryLoad("libdl.so.2", out var handle))
                    return handle;

                return IntPtr.Zero;
            };
        }
    }

    public static AssimpContext CreateContext()
    {
        var context = new AssimpContext();
        context.SetConfig(new NormalSmoothingAngleConfig(90.0f));
        return context;
    }
}
