using System.Reflection;
using System.Runtime.Versioning;
using System.Xml.Linq;
using TestSupport;
using WadTool.Sessions;

namespace WadTool.Tests.Architecture;

/// <summary>
/// Keeps WadTool.Core free of a user interface, so its state and its tests run on every platform: it targets plain .NET, turns on no UI framework in its project file, references
/// only the libraries of the wad data, of the neutral workbench and of the extensions, and its compiled assembly references no UI assembly.
/// </summary>
[TestClass]
public sealed class WadToolCoreArchitectureTests
{
    private const string Project = "WadTool.Core";

    private static readonly Assembly s_core = typeof(IWadWorkspace).Assembly;

    // Assemblies of the UI frameworks and of the UI libraries of the repository.
    private static readonly string[] s_uiAssemblies =
    [
        "PresentationCore", "PresentationFramework", "System.Windows.Forms", "System.Xaml", "UIAutomationClient", "UIAutomationTypes", "WindowsBase",
        "DarkUI", "DarkUI.WPF", "TombLib.WPF", "TombLib.Workbench.Wpf", "TombLib.Workbench.Wpf.Hosting"
    ];

    [TestMethod]
    public void TheProjectTargetsPlainDotNet()
    {
        var framework = s_core.GetCustomAttribute<TargetFrameworkAttribute>();

        Assert.IsNotNull(framework);
        Assert.IsFalse(framework.FrameworkName.Contains("-windows", StringComparison.Ordinal), framework.FrameworkName);
    }

    [TestMethod]
    public void TheProjectFileTurnsOnNoUiFramework()
    {
        XDocument project = XDocument.Load(ProjectSources.ProjectFileOf(Project));

        string[] settings = [.. project.Descendants()
            .Where(static element => element.Name.LocalName is "UseWPF" or "UseWindowsForms" or "FrameworkReference" or "Reference")
            .Select(static element => element.Name.LocalName)];

        CollectionAssert.AreEqual(Array.Empty<string>(), settings, Project + " turns on a UI framework or references an assembly by file.");
    }

    [TestMethod]
    public void TheProjectReferencesTheWadDataTheNeutralWorkbenchAndTheExtensionsOnly()
    {
        string[] references = [.. XDocument.Load(ProjectSources.ProjectFileOf(Project)).Descendants("ProjectReference")
            .Select(static reference => Path.GetFileNameWithoutExtension(((string?)reference.Attribute("Include") ?? string.Empty).Replace('\\', '/')))
            .Order(StringComparer.Ordinal)];

        CollectionAssert.AreEqual(new[] { "TombLib.Data", "TombLib.Extensions.GameData", "TombLib.Extensions.Hosting", "TombLib.Workbench", "WadTool.Extensions" }, references, "A new reference of " + Project + " is a decision of its layer: no application, no renderer, no UI library.");
    }

    [TestMethod]
    public void TheCompiledAssemblyReferencesNoUiAssembly()
    {
        string[] referenced = [.. s_core.GetReferencedAssemblies().Select(static name => name.Name ?? string.Empty).Where(name => s_uiAssemblies.Contains(name, StringComparer.Ordinal))];

        CollectionAssert.AreEqual(Array.Empty<string>(), referenced, Project + " references a UI assembly.");
    }
}
