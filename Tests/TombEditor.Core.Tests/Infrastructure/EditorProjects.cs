using TestSupport;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Where the projects of Tomb Editor are, for the architecture tests that read their sources from the working tree.
/// </summary>
internal static class EditorProjects
{
    /// <summary>The WPF application.</summary>
    public const string App = "TombEditor";

    /// <summary>The part of the editor that needs no user interface.</summary>
    public const string Core = "TombEditor.Core";

    /// <summary>The projects of the editor.</summary>
    public static readonly string[] All = [App, Core];

    /// <summary>Gets the root of the repository.</summary>
    public static string RepositoryRoot { get; } = RepositoryLocator.FindRoot();

    /// <summary>Gets the folder of a project.</summary>
    /// <param name="project">The name of the project.</param>
    /// <returns>The full path of its folder.</returns>
    public static string FolderOf(string project)
        => Path.Combine(RepositoryRoot, project);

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
        string bin = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;
        string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;

        return Directory.EnumerateFiles(FolderOf(project), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains(bin, StringComparison.Ordinal) && !file.Contains(obj, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(static file => (Path.GetRelativePath(RepositoryRoot, file).Replace('\\', '/'), File.ReadAllText(file)));
    }
}
