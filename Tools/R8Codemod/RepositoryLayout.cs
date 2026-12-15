namespace R8Codemod;

/// <summary>
/// Where the files of the hosts are: the repository root, the folders that a scan skips and the projects by their short names of the R8 plan (section 2.1). It mirrors
/// <c>SourceScanner</c> and <c>HostProjects</c> of DarkUI.WPF.Tests, and a test compares the codemod with the guards that use them.
/// </summary>
internal static class RepositoryLayout
{
    /// <summary>The name of the files that belong to no project of the list.</summary>
    public const string Other = "Other";

    /// <summary>The file that only the repository root holds.</summary>
    public const string SolutionFile = "Tomb Editor.slnx";

    /// <summary>The folder of DarkUI.WPF, the library that defines the keys and is not a host.</summary>
    public const string LibraryFolder = "DarkUI/DarkUI.WPF";

    // The folders that no scan reads, by name at any depth, every folder whose name ends in .Tests, and the Tools folder at the root.
    private static readonly string[] s_excludedFolders =
    [
        "bin", "obj", ".git", ".vs", ".vscode", ".claude", "node_modules", "artifacts", "TestResults", "packages", "Tests",
        "Build (x64)", "BuildRelease (x64)", "Build (x86)", "BuildRelease (x86)", "Modernization Archive", "Libs"
    ];

    // The longer folder of two that share a prefix comes first; every folder ends with a slash.
    private static readonly (string Name, string Folder)[] s_projects =
    [
        ("TE", "TombEditor/"),
        ("TI", "TombIDE/TombIDE/"),
        ("SS", "TombIDE/TombIDE.ScriptingStudio/"),
        ("WB", "TombLib/TombLib.Workbench.Wpf/"),
        ("TLW", "TombLib/TombLib.WPF/"),
        ("WT", "WadTool/"),
        ("ST", "SoundTool/"),
        ("Demo", "DarkUI/DarkUI.WPF.Demo/")
    ];

    /// <summary>The project names, with <see cref="Other"/> last.</summary>
    public static IReadOnlyList<string> ProjectNames { get; } = [.. s_projects.Select(static project => project.Name), Other];

    /// <summary>Finds the repository root, the folder with <c>Tomb Editor.slnx</c>, at or above a folder.</summary>
    public static string? FindRoot(string start)
    {
        var directory = new DirectoryInfo(Path.GetFullPath(start));

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFile)))
                return directory.FullName;

            directory = directory.Parent;
        }

        return null;
    }

    /// <summary>Gets the path of a file relative to the root, with forward slashes.</summary>
    public static string Relative(string root, string path)
        => Path.GetRelativePath(root, path).Replace('\\', '/');

    /// <summary>Gets a value that tells whether a file belongs to the library DarkUI.WPF, which the codemod never edits.</summary>
    public static bool IsLibrary(string relativePath)
        => relativePath.StartsWith(LibraryFolder + "/", StringComparison.Ordinal);

    /// <summary>Gets the project of a file by its short name.</summary>
    public static string ProjectOf(string relativePath)
    {
        foreach ((string name, string folder) in s_projects)
        {
            if (relativePath.StartsWith(folder, StringComparison.Ordinal))
                return name;
        }

        return Other;
    }

    /// <summary>
    /// Lists the XAML and C# files of a path: the file itself, or the files below a folder without the folders that a scan skips and without DarkUI.WPF. A file that is
    /// named directly is listed unless it belongs to the library.
    /// </summary>
    public static IEnumerable<string> Files(string root, string path)
    {
        string full = Path.GetFullPath(path);

        if (File.Exists(full))
        {
            if (IsSource(full) && !IsLibrary(Relative(root, full)))
                yield return full;

            yield break;
        }

        foreach (string file in Walk(root, full))
            yield return file;
    }

    private static IEnumerable<string> Walk(string root, string folder)
    {
        if (IsLibrary(Relative(root, folder) + "/"))
            yield break;

        foreach (string file in Directory.EnumerateFiles(folder).Where(IsSource).Order(StringComparer.Ordinal))
            yield return file;

        foreach (string sub in Directory.EnumerateDirectories(folder).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(sub);

            // The Tools folder at the root holds the codemod itself and ViewRender, which name the old keys on purpose; the guards skip it too.
            bool isRootTools = string.Equals(name, "Tools", StringComparison.OrdinalIgnoreCase) && Relative(root, folder) == ".";

            if (isRootTools || s_excludedFolders.Contains(name, StringComparer.OrdinalIgnoreCase) || name.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (string file in Walk(root, sub))
                yield return file;
        }
    }

    private static bool IsSource(string path)
        => path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
}
