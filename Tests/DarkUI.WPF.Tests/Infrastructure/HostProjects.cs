namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The projects that read DarkUI.WPF, by the short names of the R8 plan (section 2.1). A host guard test counts per project, so that each app
/// lane lowers its own ceiling.
/// </summary>
internal static class HostProjects
{
    /// <summary>The name of the files that belong to no project of the list: other libraries of the product that read DarkUI.WPF.</summary>
    public const string Other = "Other";

    // The longer folder of two that share a prefix comes first; every folder ends with a slash.
    // A project may have more than one folder (the workbench has two).
    private static readonly (string Name, string Folder)[] s_projects =
    [
        ("TE", "TombEditor/"),
        ("TIW", "TombIDE/TombIDE.Wpf/"),
        ("SS", "TombIDE/TombIDE.ScriptingStudio/"),
        ("TI", "TombIDE/TombIDE/"),
        ("WB", "TombLib/TombLib.Workbench.Wpf/"),
        ("WB", "TombLib/TombLib.Workbench.Wpf.Hosting/"),
        ("TLW", "TombLib/TombLib.WPF/"),
        ("WT", "WadTool/"),
        ("ST", "SoundTool/"),
        ("Demo", "DarkUI/DarkUI.WPF.Demo/")
    ];

    /// <summary>The project names, with <see cref="Other"/> last. A ratchet has a ceiling for every one of them, so a new project cannot hide.</summary>
    public static IReadOnlyList<string> Names { get; } = [.. s_projects.Select(static project => project.Name).Distinct(), Other];

    /// <summary>Gets the project of a file, or <see langword="null"/> for DarkUI.WPF itself, which is the library and not a host.</summary>
    public static string? Of(SourceFile file)
    {
        if (file.RelativePath.StartsWith("DarkUI/DarkUI.WPF/", StringComparison.Ordinal))
            return null;

        foreach ((string name, string folder) in s_projects)
        {
            if (file.RelativePath.StartsWith(folder, StringComparison.Ordinal))
                return name;
        }

        return Other;
    }

    /// <summary>Every file of the hosts, with its project.</summary>
    public static IEnumerable<(string Project, SourceFile File)> HostFiles()
    {
        foreach (SourceFile file in SourceScanner.Files)
        {
            string? project = Of(file);

            if (project is not null)
                yield return (project, file);
        }
    }

    /// <summary>Starts a table of counts, one row for every project, so that a project with nothing to count still has a ceiling.</summary>
    public static SortedDictionary<string, SortedDictionary<string, int>> NewTable()
    {
        var table = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);

        foreach (string name in Names)
            table[name] = new SortedDictionary<string, int>(StringComparer.Ordinal);

        return table;
    }
}
