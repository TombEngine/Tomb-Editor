using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Loads the code of an extension, makes its entry and lets it register what it adds.
/// </summary>
/// <param name="environment">The program.</param>
/// <param name="services">Makes the services that the constructor of an entry can ask for.</param>
public sealed class ExtensionStarter(ExtensionEnvironment environment, ExtensionServicesFactory services)
{
    /// <summary>
    /// Starts an extension.
    /// </summary>
    /// <param name="extension">An extension without a problem.</param>
    /// <param name="givers">The extensions that it uses and that run.</param>
    /// <returns>The extension with what it added.</returns>
    /// <remarks>This runs code of the extension, so any exception can come out of it.</remarks>
    public RunningExtension Start(FoundExtension extension, IEnumerable<RunningExtension> givers)
    {
        if (extension is not { Manifest: { } manifest, Problem: null })
            throw new ArgumentException("The extension cannot be started: " + extension.Problem, nameof(extension));

        ExtensionShare[] shares = [.. givers.Select(static giver => giver.Share).OfType<ExtensionShare>()];
        string folder = Path.GetFullPath(extension.Folder);
        string file = Path.Combine(folder, manifest.AssemblyFile);
        var context = new ExtensionLoadContext(manifest, file, environment.Libraries, shares.Select(static share => share.Library));

        Assembly assembly = context.LoadFromAssemblyPath(file);
        Assembly? sharedLibrary = manifest.SharedFile is { } sharedFile ? context.LoadFromAssemblyPath(Path.Combine(folder, sharedFile)) : null;
        var registration = new ExtensionRegistration(sharedLibrary);

        RunSettings? runSettings = extension.IsForThisRun ? services.CreateRunSettings() : null;

        ExtensionEntry.Create(assembly, services.Create(extension.Folder, manifest, shares, runSettings)).Register(registration);
        context.IsRunning = true;

        return new(manifest, extension.Folder, registration.Commands, registration.Options) { Share = registration.Shared, RunSettings = runSettings };
    }
}
