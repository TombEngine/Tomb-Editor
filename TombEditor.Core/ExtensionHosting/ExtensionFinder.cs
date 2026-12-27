using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Finds the extensions in the folder of the extensions and checks what can be checked without running their code.
/// </summary>
public static class ExtensionFinder
{
    /// <summary>
    /// Finds the extensions.
    /// </summary>
    /// <param name="root">The folder that has one folder for each extension. It need not exist.</param>
    /// <returns>The extensions by name, those with a problem included. A folder without a description file is no extension.</returns>
    /// <exception cref="IOException">The folder cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder cannot be read.</exception>
    public static IReadOnlyList<FoundExtension> Find(string root)
    {
        if (!Directory.Exists(root))
            return [];

        FoundExtension[] found = Directory.GetDirectories(root)
            .Where(static folder => File.Exists(Path.Combine(folder, ExtensionManifestReader.FileName)))
            .Select(Inspect)
            .ToArray();

        HashSet<string> sharedIds = found
            .Where(static extension => extension.Manifest is not null)
            .GroupBy(static extension => extension.Manifest!.Id, StringComparer.OrdinalIgnoreCase)
            .Where(static group => group.Count() > 1)
            .Select(static group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return
        [
            .. found
                .Select(extension => extension.Manifest is { } manifest && sharedIds.Contains(manifest.Id)
                    ? extension with { Problem = $"Two folders hold an extension with the id \"{manifest.Id}\"." }
                    : extension)
                .OrderBy(static extension => extension.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(static extension => extension.Folder, StringComparer.OrdinalIgnoreCase)
        ];
    }

    private static FoundExtension Inspect(string folder)
    {
        try
        {
            ExtensionManifest manifest = ExtensionManifestReader.Read(Path.Combine(folder, ExtensionManifestReader.FileName));

            return new(folder, manifest, FindProblem(Path.Combine(folder, manifest.AssemblyFile)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new(folder, null, exception.Message);
        }
    }

    private static string? FindProblem(string assemblyFile)
        => File.Exists(assemblyFile) ? ExtensionCompatibility.FindProblem(assemblyFile) : $"The file {Path.GetFileName(assemblyFile)} is missing.";
}
