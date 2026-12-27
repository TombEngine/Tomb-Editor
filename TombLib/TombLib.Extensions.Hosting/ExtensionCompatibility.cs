using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Tells whether an extension fits the program, by the versions of the extension libraries that its DLL was built with. The DLL is read as data, so none of its code runs.
/// </summary>
/// <remarks>
/// The version of the program does not count: the libraries have versions of their own, so an extension keeps working with new versions of the program until a library changes in a way that breaks it.
/// </remarks>
internal static class ExtensionCompatibility
{
    /// <summary>
    /// Finds out why the program cannot run an extension.
    /// </summary>
    /// <param name="assemblyFile">The full path of the DLL of the extension, which exists.</param>
    /// <param name="environment">The program.</param>
    /// <returns>The reason for the user, or <see langword="null"/> when the extension fits.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    public static string? FindProblem(string assemblyFile, ExtensionEnvironment environment)
    {
        try
        {
            IReadOnlyDictionary<string, Version> references = ReadReferences(assemblyFile);

            return references.ContainsKey(typeof(IExtension).Assembly.GetName().Name!)
                ? environment.Libraries
                    .Where(library => references.ContainsKey(library.Name!))
                    .Select(library => FindProblem(references[library.Name!], library, environment.ProgramName))
                    .FirstOrDefault(static problem => problem is not null)
                : $"{Path.GetFileName(assemblyFile)} does not use {typeof(IExtension).Assembly.GetName().Name}.";
        }
        catch (BadImageFormatException)
        {
            return $"{Path.GetFileName(assemblyFile)} is damaged or no .NET library.";
        }
    }

    /// <summary>
    /// Compares the version of a library that an extension was built with to the one that the program has.
    /// </summary>
    /// <param name="builtWith">The version of the extension.</param>
    /// <param name="own">The library of the program.</param>
    /// <param name="program">The name of the program.</param>
    /// <returns>The reason for the user, or <see langword="null"/> when the versions fit.</returns>
    public static string? FindProblem(Version builtWith, AssemblyName own, string program)
    {
        Version version = own.Version!;
        string versions = $"({own.Name} {builtWith.ToString(2)}, and this {program} has {version.ToString(2)})";

        if (builtWith.Major < version.Major)
            return $"It is made for older versions of {program} {versions}. Ask its author for a new version.";

        return builtWith.Major > version.Major || builtWith.Minor > version.Minor
            ? $"It needs a newer {program} {versions}."
            : null;
    }

    private static IReadOnlyDictionary<string, Version> ReadReferences(string assemblyFile)
    {
        using var reader = new PEReader(File.OpenRead(assemblyFile));

        if (!reader.HasMetadata)
            throw new BadImageFormatException();

        MetadataReader metadata = reader.GetMetadataReader();
        var references = new Dictionary<string, Version>(StringComparer.OrdinalIgnoreCase);

        foreach (AssemblyReference reference in metadata.AssemblyReferences.Select(metadata.GetAssemblyReference))
            references[metadata.GetString(reference.Name)] = reference.Version;

        return references;
    }
}
