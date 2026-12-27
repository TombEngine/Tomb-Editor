using System;
using System.Reflection;
using System.Runtime.Loader;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Loads the libraries of one extension apart from those of the editor and of the other extensions, so each can bring its own version of a library.
/// </summary>
/// <remarks>
/// The library that both sides pass objects through has to be the one of the editor, or the types on both sides would differ although they have the same name. A copy in the folder of
/// the extension is left alone.
/// </remarks>
internal sealed class ExtensionLoadContext : AssemblyLoadContext
{
    private static readonly string s_sharedLibrary = typeof(IEditorExtension).Assembly.GetName().Name!;

    private readonly AssemblyDependencyResolver _resolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionLoadContext"/> class.
    /// </summary>
    /// <param name="id">The id of the extension, which names the context in a debugger.</param>
    /// <param name="assemblyFile">The full path of the DLL of the extension.</param>
    public ExtensionLoadContext(string id, string assemblyFile)
        : base(id)
        => _resolver = new(assemblyFile);

    /// <inheritdoc />
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        // No answer makes the runtime take the library of the editor.
        if (string.Equals(assemblyName.Name, s_sharedLibrary, StringComparison.OrdinalIgnoreCase))
            return null;

        return _resolver.ResolveAssemblyToPath(assemblyName) is { } path ? LoadFromAssemblyPath(path) : null;
    }

    /// <inheritdoc />
    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        => _resolver.ResolveUnmanagedDllToPath(unmanagedDllName) is { } path ? LoadUnmanagedDllFromPath(path) : IntPtr.Zero;
}
