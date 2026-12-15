using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using TombLib.WPF;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The dependency guard of the theme library (slice G3, R9 plan section 7): it sits on DarkUI.WPF, the engine-neutral color theme packages of CodeKit,
/// the Toolkit color-space package and the logging abstractions, and nothing else, so WadTool and SoundTool, which reach it through TombLib.WPF, get no editor, no AvalonEdit and no scripting stack.
/// </summary>
[TestClass]
public class ThemingArchitectureTests
{
    private static readonly string[] s_allowedProjects = ["DarkUI.WPF"];

    private static readonly string[] s_allowedPackages = ["Microsoft.Extensions.Logging.Abstractions", "Nickelony.CodeKit.ColorThemes", "Nickelony.Toolkit.ColorSpaces"];

    // What a project of these roots must never reach, by name: the scripting projects, the editor packages of CodeKit and the AvalonEdit package.
    private static readonly string[] s_forbiddenPrefixes = ["TombLib.Scripting", "Nickelony.CodeKit.Editor"];

    [TestMethod]
    public void TheThemeLibrary_ReferencesOnlyDarkUiAndTheColorPackages()
    {
        XDocument project = XDocument.Load(Path.Combine(FindRepositoryRoot(), "TombLib", "TombLib.Theming.Wpf", "TombLib.Theming.Wpf.csproj"));

        string[] projects = [.. project.Descendants("ProjectReference").Select(static reference => ProjectName((string?)reference.Attribute("Include")))];
        string[] packages = [.. project.Descendants("PackageReference").Select(static reference => (string?)reference.Attribute("Include") ?? string.Empty)];

        CollectionAssert.AreEquivalent(s_allowedProjects, projects, "project references of TombLib.Theming.Wpf");
        CollectionAssert.AreEquivalent(s_allowedPackages, packages, "package references of TombLib.Theming.Wpf");
    }

    [TestMethod]
    public void TheAssemblyOfTheThemeLibrary_ReferencesNoEditorNoAvalonEditAndNoScriptingAssembly()
    {
        AssertNoForbiddenReference(typeof(AppThemeService).Assembly);
    }

    [TestMethod]
    public void TheAssemblyOfTombLibWpf_ReferencesNoEditorNoAvalonEditAndNoScriptingAssembly()
    {
        AssertNoForbiddenReference(typeof(WPFInitializer).Assembly);
    }

    [DataTestMethod]
    [DataRow("WadTool", "WadTool.csproj")]
    [DataRow("SoundTool", "SoundTool.csproj")]
    [DataRow("TombEditor", "TombEditor.csproj")]
    public void TheProjectClosureOfAToolThatHasNoEditor_HasNoScriptingProjectNoEditorPackageAndNoAvalonEdit(string folder, string file)
    {
        string root = FindRepositoryRoot();
        string path = Path.Combine(root, folder, file);
        var closure = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        CollectClosure(path, closure);

        Assert.IsTrue(closure.ContainsKey("TombLib.Theming.Wpf"), "the closure reaches the theme library through TombLib.WPF, or this test looks at the wrong projects");

        foreach (string project in closure.Keys)
            Assert.IsFalse(IsForbidden(project), $"{file}: the project closure holds {project}");

        foreach (string projectPath in closure.Values)
        {
            foreach (string package in XDocument.Load(projectPath).Descendants("PackageReference").Select(static reference => (string?)reference.Attribute("Include") ?? string.Empty))
                Assert.IsFalse(IsForbidden(package), $"{file}: {Path.GetFileName(projectPath)} references the package {package}");
        }

        // The restore knows the packages that come with the packages: when the project was restored, they are checked too.
        string assets = Path.Combine(root, folder, "obj", "project.assets.json");

        if (!File.Exists(assets))
            return;

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(assets));

        foreach (JsonProperty library in document.RootElement.GetProperty("libraries").EnumerateObject())
            Assert.IsFalse(IsForbidden(library.Name.Split('/')[0]), $"{file}: the restored closure holds {library.Name}");
    }

    private static void AssertNoForbiddenReference(Assembly assembly)
    {
        string[] references = [.. assembly.GetReferencedAssemblies().Select(static name => name.Name ?? string.Empty)];

        Assert.IsTrue(references.Length > 0);

        foreach (string reference in references)
            Assert.IsFalse(IsForbidden(reference), $"{assembly.GetName().Name} references {reference}");
    }

    private static bool IsForbidden(string name)
        => s_forbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) || name.Contains("AvalonEdit", StringComparison.OrdinalIgnoreCase);

    // The projects that a project reaches through its project references, by name, with the path of each.
    private static void CollectClosure(string projectPath, Dictionary<string, string> closure)
    {
        string name = Path.GetFileNameWithoutExtension(projectPath);

        if (!closure.TryAdd(name, projectPath))
            return;

        foreach (XElement reference in XDocument.Load(projectPath).Descendants("ProjectReference"))
        {
            string include = ((string?)reference.Attribute("Include") ?? string.Empty).Replace('\\', Path.DirectorySeparatorChar);

            CollectClosure(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(projectPath) ?? string.Empty, include)), closure);
        }
    }

    private static string ProjectName(string? include)
        => Path.GetFileNameWithoutExtension((include ?? string.Empty).Replace('\\', Path.DirectorySeparatorChar));

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
                return directory.FullName;
        }

        throw new AssertFailedException("The folder of Tomb Editor.sln was not found above the test output.");
    }
}
