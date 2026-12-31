using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Loads the libraries of one extension apart from those of the program and of the other extensions, so each can bring its own version of a library.
/// </summary>
/// <remarks>
/// The libraries that both sides pass objects through have to be the ones of the program, or the types on both sides would differ although they have the same name. The same is true of the
/// libraries that other extensions share with this one. A copy in the folder of the extension is left alone; that of a shared library is used when the giver does not run.
/// </remarks>
internal sealed class ExtensionLoadContext : AssemblyLoadContext
{
    private readonly HashSet<string?> _programLibraries;
    private readonly Dictionary<string, Assembly> _givenLibraries;
    private readonly AssemblyDependencyResolver _resolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionLoadContext"/> class.
    /// </summary>
    /// <param name="manifest">The description of the extension, whose id names the context in a debugger.</param>
    /// <param name="assemblyFile">The full path of the DLL of the extension.</param>
    /// <param name="programLibraries">The libraries through which the program and the extension pass objects to each other.</param>
    /// <param name="givenLibraries">The libraries that other extensions share with this one, as they were loaded for them.</param>
    public ExtensionLoadContext(ExtensionManifest manifest, string assemblyFile, IEnumerable<AssemblyName> programLibraries, IEnumerable<Assembly> givenLibraries)
        : base(manifest.Id)
    {
        Manifest = manifest;
        _resolver = new(assemblyFile);
        _programLibraries = programLibraries.Select(static library => library.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _givenLibraries = givenLibraries.ToDictionary(static library => library.GetName().Name!, StringComparer.OrdinalIgnoreCase);

        // The resolver leaves out a DLL that the .deps.json of the extension does not name, such as one that the author copied into the folder by hand. It counts only when the program does not
        // have the library either, so a file that was left over in the folder replaces none of the program.
        Resolving += (_, library) => LoadFromFolder(Path.GetDirectoryName(assemblyFile) ?? string.Empty, library);
    }

    /// <summary>Gets the description of the extension.</summary>
    public ExtensionManifest Manifest { get; }

    /// <summary>Gets or sets a value indicating whether the extension has started. What it registered before counts from then on.</summary>
    public bool IsRunning { get; set; }

    /// <inheritdoc />
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        // No answer makes the runtime take the library of the program.
        if (_programLibraries.Contains(assemblyName.Name))
            return null;

        if (assemblyName.Name is { } name && _givenLibraries.TryGetValue(name, out Assembly? given))
            return given;

        return _resolver.ResolveAssemblyToPath(assemblyName) is { } path ? LoadFromAssemblyPath(path) : null;
    }

    private Assembly? LoadFromFolder(string folder, AssemblyName library)
    {
        string file = Path.Combine(folder, library.Name + ".dll");

        return !_programLibraries.Contains(library.Name) && File.Exists(file) ? LoadFromAssemblyPath(file) : null;
    }

    /// <inheritdoc />
    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        => _resolver.ResolveUnmanagedDllToPath(unmanagedDllName) is { } path ? LoadUnmanagedDllFromPath(path) : IntPtr.Zero;
}
