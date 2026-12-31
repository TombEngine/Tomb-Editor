using System.Xml.Linq;
using TestSupport;

namespace TombLib.Tests.Architecture;

/// <summary>
/// The projects of the <c>TombLib</c> folder, the layer of the suite each belongs to, and the projects each references. The layers are horizontal: the level
/// and wad data at the bottom, the compilers and the shared support code on it, rendering above the support code, and the WPF libraries on top; the scripting
/// and workbench libraries stand beside them, and what the programs for levels and wads add to the workbench is on both. The applications sit on top of everything and are the only projects that reference the compilers.
/// </summary>
internal static class TombLibProjectGraph
{
    /// <summary>
    /// Every project directly under <c>TombLib/</c>, with the projects it references, by project name. A reference here is a decision: a new one goes into
    /// the list of its project only when the layers allow it (<see cref="ProjectLayer.MayUse"/>).
    /// </summary>
    public static readonly IReadOnlyList<TombLibProject> Projects =
    [
        new("TombLib.Data", ProjectLayer.Data, []),

        new("TombLib.Compilers", ProjectLayer.Compilers, ["TombLib.Data"]),

        new("TombLib", ProjectLayer.Support, ["TombLib.Data"]),
        new("TombLib.Updates", ProjectLayer.Support, []),

        new("TombLib.Rendering.Graphics", ProjectLayer.Rendering, []),
        new("TombLib.Rendering.Graphics.Vulkan", ProjectLayer.Rendering, ["TombLib.Rendering.Graphics"]),
        new("TombLib.Rendering.Graphics.DX11", ProjectLayer.Rendering, ["TombLib.Rendering.Graphics"]),
        new("TombLib.Rendering.Graphics.OpenGL", ProjectLayer.Rendering, ["TombLib.Rendering.Graphics"]),
        new("TombLib.Rendering", ProjectLayer.Rendering, ["TombLib", "TombLib.Rendering.Graphics"]),

        new("TombLib.Scripting", ProjectLayer.Scripting, []),
        new("TombLib.Scripting.GameFlowScript", ProjectLayer.Scripting, ["TombLib.Scripting"]),
        new("TombLib.Scripting.IrisScript", ProjectLayer.Scripting, ["IrisScript.Compiler", "IrisScript.LanguageService", "TombLib.Scripting"]),
        new("TombLib.Scripting.Lua", ProjectLayer.Scripting, ["TombLib.Scripting"]),
        new("TombLib.Scripting.TRX", ProjectLayer.Scripting, ["TombLib.Scripting"]),
        new("TombLib.Scripting.Engines", ProjectLayer.Scripting,
            ["TombLib.Scripting", "TombLib.Scripting.GameFlowScript", "TombLib.Scripting.IrisScript", "TombLib.Scripting.Lua", "TombLib.Scripting.TRX"]),

        new("TombLib.Workbench", ProjectLayer.Workbench, []),
        new("TombLib.Extensions", ProjectLayer.Workbench, []),
        new("TombLib.Extensions.Hosting", ProjectLayer.Workbench, ["TombLib.Extensions", "TombLib.Workbench"]),
        new("TombLib.Extensions.GameData", ProjectLayer.LevelWorkbench, ["TombLib.Data", "TombLib.Extensions", "TombLib.Extensions.Hosting"]),

        new("TombLib.Extensions.Wpf", ProjectLayer.Wpf, ["TombLib.Extensions"]),
        new("TombLib.Icons", ProjectLayer.Wpf, ["DarkUI.WPF"]),
        new("TombLib.Theming.Wpf", ProjectLayer.Wpf, ["DarkUI.WPF"]),
        new("TombLib.Scripting.Wpf", ProjectLayer.Wpf, ["TombLib.Scripting", "TombLib.Theming.Wpf"]),
        new("TombLib.WPF", ProjectLayer.Wpf,
            [
                "DarkUI.WPF", "TombLib", "TombLib.Icons", "TombLib.Rendering", "TombLib.Rendering.Graphics", "TombLib.Rendering.Graphics.DX11",
                "TombLib.Rendering.Graphics.OpenGL", "TombLib.Rendering.Graphics.Vulkan", "TombLib.Theming.Wpf", "TombLib.Updates"
            ]),
        new("TombLib.Workbench.Wpf.Hosting", ProjectLayer.Wpf, ["DarkUI.WPF", "TombLib.Extensions.Hosting", "TombLib.Extensions.Wpf", "TombLib.Icons", "TombLib.WPF", "TombLib.Workbench"]),
        new("TombLib.Workbench.Wpf", ProjectLayer.Wpf,
            ["DarkUI.WPF", "TombLib", "TombLib.Icons", "TombLib.Theming.Wpf", "TombLib.WPF", "TombLib.Workbench", "TombLib.Workbench.Wpf.Hosting"]),
    ];

    /// <summary>Gets the names of the projects directly under <c>TombLib/</c> in the working tree; the tools in deeper folders are not libraries.</summary>
    /// <returns>The project names, ordered.</returns>
    public static IReadOnlyList<string> FindProjectsOnDisk()
    {
        string folder = Path.Combine(RepositoryLocator.FindRoot(), "TombLib");

        return [.. Directory.EnumerateDirectories(folder)
            .SelectMany(directory => Directory.EnumerateFiles(directory, "*.csproj"))
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>Reads the projects that a project of the <c>TombLib</c> folder references in the working tree.</summary>
    /// <param name="project">The project name, which is also the name of its folder and its project file.</param>
    /// <returns>The names of the referenced projects, ordered.</returns>
    public static IReadOnlyList<string> ReadProjectReferences(string project)
    {
        string projectFile = Path.Combine(RepositoryLocator.FindRoot(), "TombLib", project, project + ".csproj");

        return [.. XDocument.Load(projectFile).Descendants("ProjectReference")
            .Select(reference => (string?)reference.Attribute("Include") ?? string.Empty)
            .Select(include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>Finds a project of the map.</summary>
    /// <param name="name">The project name.</param>
    /// <returns>The project, or <see langword="null"/> when the map does not list it.</returns>
    public static TombLibProject? Find(string name)
        => Projects.FirstOrDefault(project => project.Name == name);
}

/// <summary>A project of the <c>TombLib</c> folder.</summary>
/// <param name="Name">The project name, which is also the name of its folder and its project file.</param>
/// <param name="Layer">The layer it belongs to.</param>
/// <param name="References">The projects it references: those of the <c>TombLib</c> folder and the few from elsewhere in the repository.</param>
internal sealed record TombLibProject(string Name, ProjectLayer Layer, string[] References)
{
    /// <inheritdoc/>
    public override string ToString()
        => Name;
}

/// <summary>A horizontal layer of the TombLib projects.</summary>
/// <param name="Name">The name used in failure messages.</param>
/// <param name="MayUse">The lower layers whose projects a project of this layer may reference; it may always reference the projects of its own layer.</param>
internal sealed record ProjectLayer(string Name, ProjectLayer[] MayUse)
{
    /// <summary>The level and wad model with its IO and the analysis over it; usable alone on every platform.</summary>
    public static readonly ProjectLayer Data = new("data", []);

    /// <summary>The classic and TombEngine level compilers and the pathfinding generators, on the data alone.</summary>
    public static readonly ProjectLayer Compilers = new("compilers", [Data]);

    /// <summary>The code that the tools share beside the compilers: renderer support, input, user data, undo, logging, configuration and updates.</summary>
    public static readonly ProjectLayer Support = new("support", [Data]);

    /// <summary>The renderer and its graphics device layer.</summary>
    public static readonly ProjectLayer Rendering = new("rendering", [Support, Data]);

    /// <summary>The script languages of TombIDE, without user interface.</summary>
    public static readonly ProjectLayer Scripting = new("scripting", []);

    /// <summary>The tool shell without user interface: commands, settings and the agent bridge.</summary>
    public static readonly ProjectLayer Workbench = new("workbench", []);

    /// <summary>What the programs for levels and wads add to the tool shell, without user interface.</summary>
    public static readonly ProjectLayer LevelWorkbench = new("level workbench", [Workbench, Data]);

    /// <summary>The WPF libraries: controls, theming, icons, dialogs, the script editor and the workbench window.</summary>
    public static readonly ProjectLayer Wpf = new("WPF", [Rendering, Support, Data, Scripting, Workbench]);

    /// <summary>Gets whether a project of this layer may reference a project of another layer.</summary>
    /// <param name="other">The layer of the referenced project.</param>
    /// <returns><see langword="true"/> for its own layer and the layers of <see cref="MayUse"/>.</returns>
    public bool Allows(ProjectLayer other)
        => other == this || MayUse.Contains(other);

    /// <inheritdoc/>
    public override string ToString()
        => Name;
}
