using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Loads the libraries of one extension apart from those of the program and of the other extensions, so each can bring its own version of a library.
/// </summary>
/// <remarks>
/// The libraries that both sides pass objects through have to be the ones of the program, or the types on both sides would differ although they have the same name. A copy in the folder of
/// the extension is left alone.
/// </remarks>
internal sealed class ExtensionLoadContext : AssemblyLoadContext
{
    private readonly HashSet<string?> _sharedLibraries;
    private readonly AssemblyDependencyResolver _resolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionLoadContext"/> class.
    /// </summary>
    /// <param name="id">The id of the extension, which names the context in a debugger.</param>
    /// <param name="assemblyFile">The full path of the DLL of the extension.</param>
    /// <param name="sharedLibraries">The libraries through which the program and the extension pass objects to each other.</param>
    public ExtensionLoadContext(string id, string assemblyFile, IEnumerable<AssemblyName> sharedLibraries)
        : base(id)
    {
        _resolver = new(assemblyFile);
        _sharedLibraries = sharedLibraries.Select(static library => library.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Gets or sets a value indicating whether the extension has started. What it registered before counts from then on.</summary>
    public bool IsRunning { get; set; }

    /// <inheritdoc />
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        // No answer makes the runtime take the library of the program.
        if (_sharedLibraries.Contains(assemblyName.Name))
            return null;

        return _resolver.ResolveAssemblyToPath(assemblyName) is { } path ? LoadFromAssemblyPath(path) : null;
    }

    /// <inheritdoc />
    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        => _resolver.ResolveUnmanagedDllToPath(unmanagedDllName) is { } path ? LoadUnmanagedDllFromPath(path) : IntPtr.Zero;
}
