using System.IO;

namespace TestSupport;

/// <summary>
/// Where a project of the repository is and what C# sources it has, for the architecture tests that read the sources of an application from the working tree. A project is
/// named by its folder under the repository root, which holds its project file of the same name.
/// </summary>
/// <remarks>This file is linked into the test projects whose architecture tests read the sources of their application.</remarks>
internal static class ProjectSources
{
    /// <summary>Gets the folder of a project.</summary>
    /// <param name="project">The name of the project.</param>
    /// <returns>The full path of its folder.</returns>
    public static string FolderOf(string project)
        => Path.Combine(RepositoryLocator.FindRoot(), project);

    /// <summary>Gets the project file of a project.</summary>
    /// <param name="project">The name of the project.</param>
    /// <returns>The full path of its project file.</returns>
    public static string ProjectFileOf(string project)
        => Path.Combine(FolderOf(project), project + ".csproj");

    /// <summary>
    /// Gets the C# sources of a project with their path relative to the repository root, written with forward slashes, leaving out build output.
    /// </summary>
    /// <param name="project">The name of the project.</param>
    /// <returns>The path and the text of each source.</returns>
    public static IEnumerable<(string Path, string Source)> SourcesOf(string project)
    {
        string root = RepositoryLocator.FindRoot();
        string bin = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;
        string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;

        return Directory.EnumerateFiles(FolderOf(project), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains(bin, StringComparison.Ordinal) && !file.Contains(obj, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(file => (Path.GetRelativePath(root, file).Replace('\\', '/'), File.ReadAllText(file)));
    }
}
