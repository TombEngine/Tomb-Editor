using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Finds the extensions of the user and those that come with the program, and checks what can be checked without running their code.
/// </summary>
public static class ExtensionFinder
{
    /// <summary>
    /// Finds the extensions.
    /// </summary>
    /// <param name="environment">The program, and the folders that have one folder for each extension. They need not exist.</param>
    /// <returns>
    /// The extensions by name, those with a problem included. A folder without a description file is no extension, and one that has nothing for the program is left out. One that comes with the
    /// program is left out when the user has installed one with the same id.
    /// </returns>
    /// <exception cref="IOException">A folder cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">A folder cannot be read.</exception>
    public static IReadOnlyList<FoundExtension> Find(ExtensionEnvironment environment)
    {
        FoundExtension[] installed = FindIn(environment.Folder, environment);
        HashSet<string> installedIds = installed.Select(static extension => extension.Manifest?.Id).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

        FoundExtension[] found =
        [
            .. installed,
            .. FindIn(environment.SuppliedFolder, environment)
                .Where(extension => extension.Manifest is null || !installedIds.Contains(extension.Manifest.Id))
                .Select(static extension => extension with { IsSupplied = true })
        ];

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

    /// <summary>
    /// Looks at one folder that need not be in the folder of the extensions.
    /// </summary>
    /// <param name="folder">The full path of the folder.</param>
    /// <param name="environment">The program.</param>
    /// <returns>The extension, or what is wrong with the folder.</returns>
    public static FoundExtension FindOne(string folder, ExtensionEnvironment environment)
    {
        if (!File.Exists(Path.Combine(folder, ExtensionManifestReader.FileName)))
            return new FoundExtension(folder, null, $"There is no {ExtensionManifestReader.FileName} in the folder \"{folder}\".");

        return Inspect(folder, environment) ?? new FoundExtension(folder, null, $"It has nothing for {environment.ProgramName}.");
    }

    private static FoundExtension[] FindIn(string? parent, ExtensionEnvironment environment)
        => !Directory.Exists(parent) ? [] :
        [
            .. Directory.GetDirectories(parent)
                .Where(static folder => File.Exists(Path.Combine(folder, ExtensionManifestReader.FileName)))
                .Select(folder => Inspect(folder, environment))
                .OfType<FoundExtension>()
        ];

    // Whatever is wrong with one folder is a problem of that extension alone, because the program looks into all of them while it starts.
    private static FoundExtension? Inspect(string folder, ExtensionEnvironment environment)
    {
        try
        {
            return ExtensionManifestReader.Read(Path.Combine(folder, ExtensionManifestReader.FileName), environment.ProgramId) is { } manifest
                ? new(folder, manifest, FindProblem(folder, manifest, environment))
                : null;
        }
        catch (Exception exception)
        {
            return new FoundExtension(folder, null, exception.Message);
        }
    }

    private static string? FindProblem(string folder, ExtensionManifest manifest, ExtensionEnvironment environment)
    {
        string? missing = new[] { manifest.AssemblyFile, manifest.SharedFile }.OfType<string>().FirstOrDefault(file => !File.Exists(Path.Combine(folder, file)));

        return missing is null ? ExtensionCompatibility.FindProblem(Path.Combine(folder, manifest.AssemblyFile), environment) : $"The file {missing} is missing.";
    }
}
