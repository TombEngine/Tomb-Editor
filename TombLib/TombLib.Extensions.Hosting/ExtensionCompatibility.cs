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
        => FindProblem(Path.GetFileName(assemblyFile), File.OpenRead(assemblyFile), environment);

    /// <summary>
    /// Finds out why the program cannot run an extension, from the content of its DLL.
    /// </summary>
    /// <param name="fileName">The name of the DLL, for the reason.</param>
    /// <param name="library">The content, which is disposed.</param>
    /// <param name="environment">The program.</param>
    /// <returns>The reason for the user, or <see langword="null"/> when the extension fits.</returns>
    /// <exception cref="IOException">The content cannot be read.</exception>
    public static string? FindProblem(string fileName, Stream library, ExtensionEnvironment environment)
    {
        try
        {
            IReadOnlyDictionary<string, Version> references = ReadReferences(library);

            return references.ContainsKey(typeof(IExtension).Assembly.GetName().Name!)
                ? environment.Libraries
                    .Where(library => references.ContainsKey(library.Name!))
                    .Select(library => FindProblem(references[library.Name!], library, environment.ProgramName))
                    .FirstOrDefault(static problem => problem is not null)
                : $"{fileName} does not use {typeof(IExtension).Assembly.GetName().Name}.";
        }
        catch (Exception exception) when (exception is BadImageFormatException or OverflowException)
        {
            // The reader adds up the lengths in the file, and those of a damaged one can be any number.
            return $"{fileName} is damaged or no .NET library.";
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

        return Compare(builtWith, version) switch
        {
            VersionFit.TooNew => $"It is made for older versions of {program} {versions}. Ask its author for a new version.",
            VersionFit.TooOld => $"It needs a newer {program} {versions}.",
            _ => null
        };
    }

    /// <summary>
    /// Compares two versions by the rule for what is shared: the same major version fits, from the minor version on that is asked for.
    /// </summary>
    /// <param name="wanted">The version that is asked for.</param>
    /// <param name="own">The version that is there.</param>
    /// <returns>Whether the version that is there fits.</returns>
    public static VersionFit Compare(Version wanted, Version own)
    {
        if (own.Major > wanted.Major)
            return VersionFit.TooNew;

        return own.Major < wanted.Major || own.Minor < wanted.Minor ? VersionFit.TooOld : VersionFit.Fits;
    }

    private static IReadOnlyDictionary<string, Version> ReadReferences(Stream library)
    {
        using var reader = new PEReader(library);

        if (!reader.HasMetadata)
            throw new BadImageFormatException();

        MetadataReader metadata = reader.GetMetadataReader();
        var references = new Dictionary<string, Version>(StringComparer.OrdinalIgnoreCase);

        foreach (AssemblyReference reference in metadata.AssemblyReferences.Select(metadata.GetAssemblyReference))
            references[metadata.GetString(reference.Name)] = reference.Version;

        return references;
    }
}

/// <summary>
/// How a version that is there fits one that is asked for.
/// </summary>
internal enum VersionFit
{
    /// <summary>It fits.</summary>
    Fits,

    /// <summary>It lacks what later versions added.</summary>
    TooOld,

    /// <summary>It has a higher major version, which works in another way.</summary>
    TooNew
}
