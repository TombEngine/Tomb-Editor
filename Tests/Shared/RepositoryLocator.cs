using System;
using System.IO;

namespace TestSupport;

/// <summary>
/// Finds the root of the repository for the tests that read source files, goldens and project files from the working tree. The root is the folder
/// that holds <see cref="MarkerFile"/>, the solution file, so a project folder or a build folder never counts as the root even when it has a
/// <c>Directory.Build.props</c> of its own.
/// </summary>
/// <remarks>
/// This file is linked into every test project that reads the working tree. The search starts at the folder of the test assembly and goes up.
/// </remarks>
internal static class RepositoryLocator
{
    /// <summary>The file that only the repository root holds.</summary>
    public const string MarkerFile = "Tomb Editor.slnx";

    private static readonly Lazy<string?> s_root = new(static () => Search(AppContext.BaseDirectory));

    /// <summary>Finds the repository root above the folder of the test assembly.</summary>
    /// <returns>The full path of the repository root.</returns>
    /// <exception cref="DirectoryNotFoundException">No folder above the test assembly holds the solution file.</exception>
    public static string FindRoot()
        => s_root.Value ?? throw new DirectoryNotFoundException($"The repository root (the folder with {MarkerFile}) was not found above {AppContext.BaseDirectory}.");

    /// <summary>Finds the repository root above the folder of the test assembly, for a caller that has a fallback when there is none.</summary>
    /// <returns>The full path of the repository root, or <see langword="null"/> when the tests run outside a working tree.</returns>
    public static string? TryFindRoot()
        => s_root.Value;

    private static string? Search(string startFolder)
    {
        for (var directory = new DirectoryInfo(startFolder); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, MarkerFile)))
                return directory.FullName;
        }

        return null;
    }
}
