using System.IO;
using TestSupport;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// Finds the repository folders that the guard tests read: the sources they scan and the golden files they compare with.
/// </summary>
internal static class RepoPaths
{
    /// <summary>The repository root, the folder that holds <c>Tomb Editor.slnx</c>.</summary>
    public static string Root => RepositoryLocator.FindRoot();

    /// <summary>The committed golden files of this project. They are read from the source tree, so a regenerated file is the one to commit.</summary>
    public static string Goldens => Path.Combine(Root, "Tests", "DarkUI.WPF.Tests", "Goldens");

    /// <summary>Where a failing run writes what it measured, next to the contrast report, for a person to look at.</summary>
    public static string Artifacts => Path.Combine(Root, "artifacts");

    /// <summary>The path of a file or folder relative to the repository root, with forward slashes.</summary>
    public static string Relative(string path)
        => Path.GetRelativePath(Root, path).Replace('\\', '/');

    /// <summary>Creates the folder that holds a file, so that the file can be written.</summary>
    /// <param name="path">The path of the file.</param>
    public static void CreateDirectoryFor(string path)
        => Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new ArgumentException($"{path} has no folder.", nameof(path)));
}
