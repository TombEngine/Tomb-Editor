using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells whether an extension fits this editor, by the version of the extension library that its DLL was built with. The DLL is read as data, so none of its code runs.
/// </summary>
/// <remarks>
/// The version of the editor does not count: the library has a version of its own, so an extension keeps working with new versions of the editor until the library changes in a way that breaks it.
/// </remarks>
internal static class ExtensionCompatibility
{
    private static readonly AssemblyName s_library = typeof(IEditorExtension).Assembly.GetName();

    /// <summary>
    /// Finds out why the editor cannot run an extension.
    /// </summary>
    /// <param name="assemblyFile">The full path of the DLL of the extension, which exists.</param>
    /// <returns>The reason for the user, or <see langword="null"/> when the extension fits.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read.</exception>
    public static string? FindProblem(string assemblyFile)
    {
        try
        {
            return ReadLibraryVersion(assemblyFile) is { } version
                ? FindProblem(version, s_library.Version!)
                : $"{Path.GetFileName(assemblyFile)} does not use {s_library.Name}.";
        }
        catch (BadImageFormatException)
        {
            return $"{Path.GetFileName(assemblyFile)} is damaged or no .NET library.";
        }
    }

    /// <summary>
    /// Compares the version of the library that an extension was built with to the one that the editor has.
    /// </summary>
    /// <param name="builtWith">The version of the extension.</param>
    /// <param name="own">The version of the editor.</param>
    /// <returns>The reason for the user, or <see langword="null"/> when the versions fit.</returns>
    public static string? FindProblem(Version builtWith, Version own)
    {
        if (builtWith.Major < own.Major)
            return $"It is made for older versions of Tomb Editor (extension library {builtWith.ToString(2)}, and this Tomb Editor has {own.ToString(2)}). Ask its author for a new version.";

        return builtWith.Major > own.Major || builtWith.Minor > own.Minor
            ? $"It needs a newer Tomb Editor (extension library {builtWith.ToString(2)}, and this Tomb Editor has {own.ToString(2)})."
            : null;
    }

    private static Version? ReadLibraryVersion(string assemblyFile)
    {
        using var reader = new PEReader(File.OpenRead(assemblyFile));

        if (!reader.HasMetadata)
            throw new BadImageFormatException();

        MetadataReader metadata = reader.GetMetadataReader();

        return metadata.AssemblyReferences
            .Select(metadata.GetAssemblyReference)
            .Where(reference => metadata.StringComparer.Equals(reference.Name, s_library.Name!))
            .Select(static reference => reference.Version)
            .FirstOrDefault();
    }
}
