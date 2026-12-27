using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Loads the code of an extension, makes its entry and lets it register what it adds.
/// </summary>
/// <param name="services">Makes the services that the constructor of an entry can ask for.</param>
public sealed class ExtensionStarter(ExtensionServicesFactory services)
{
    /// <summary>
    /// Starts an extension.
    /// </summary>
    /// <param name="extension">An extension without a problem.</param>
    /// <returns>The extension with what it added.</returns>
    /// <remarks>This runs code of the extension, so any exception can come out of it.</remarks>
    public RunningExtension Start(FoundExtension extension)
    {
        if (extension is not { Manifest: { } manifest, Problem: null })
            throw new ArgumentException("The extension cannot be started: " + extension.Problem, nameof(extension));

        string file = Path.GetFullPath(Path.Combine(extension.Folder, manifest.AssemblyFile));
        Assembly assembly = new ExtensionLoadContext(manifest.Id, file).LoadFromAssemblyPath(file);
        var registration = new ExtensionRegistration();

        var entry = (IEditorExtension)ActivatorUtilities.CreateInstance(services.Create(extension.Folder, manifest), FindEntry(assembly, manifest));
        entry.Register(registration);

        return new(manifest, extension.Folder, registration.Commands, registration.Options);
    }

    private static Type FindEntry(Assembly assembly, ExtensionManifest manifest)
    {
        Type[] entries = assembly.GetExportedTypes()
            .Where(static type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IEditorExtension)))
            .ToArray();

        return entries is [var entry]
            ? entry
            : throw new InvalidDataException($"{manifest.AssemblyFile} has {entries.Length} public classes that implement {nameof(IEditorExtension)}, and it needs exactly one.");
    }
}
