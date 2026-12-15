using System.Reflection;
using System.Xml.Linq;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the Layer B rules of the target layering (plan sections 2.1 and 2.3): <c>TombLib.Scripting.Wpf</c> is the one generic
/// script editor host. It builds on the Layer A core and the CodeKit WPF packages, never on the studio, and it knows no language: a language reaches it only through the <c>IScriptLanguage</c>
/// contract of the core. The rules read the project file, the restore result, the compiled references and the source, so a
/// reference cannot slip in through any one of them.
/// </summary>
[TestClass]
public class EditorHostArchitectureTests
{
	private static readonly string[] s_studioNames = [ScriptingAssemblies.Studio];

	[TestMethod]
	public void EditorHost_IsDiscoveredFromTheRepository()
		=> CollectionAssert.Contains(ScriptingProjects.Discover(), ScriptingAssemblies.EditorHost);

	// Project file.

	[TestMethod]
	public void EditorHost_ProjectFile_IsAWpfLibraryWithNullableEnabledAndNoWindowsFormsSwitch()
	{
		ProjectFile file = ScriptingProjects.ReadProjectFile(ScriptingAssemblies.EditorHost);

		Assert.IsTrue(file.UsesWpf, "The editor host is a WPF library.");
		Assert.IsFalse(file.UsesWindowsForms, "The editor host must not use Windows Forms.");
		Assert.IsTrue(
			file.TargetFrameworks.Length == 0 || file.TargetFrameworks.All(static framework => framework == "net10.0-windows"),
			"The editor host targets net10.0-windows (the repository default).");
		Assert.AreEqual("enable", ScriptingProjects.ReadProperty(ScriptingAssemblies.EditorHost, "Nullable"), "Nullable reference types are enabled for the editor host (the default of Directory.Build.props, unless the project file says otherwise).");
	}

	[TestMethod]
	public void EditorHost_ProjectFile_ReferencesTheCoreAndTheThemingProjectAndNoStudioOrLanguageProject()
	{
		ProjectFile file = ScriptingProjects.ReadProjectFile(ScriptingAssemblies.EditorHost);

		CollectionAssert.Contains(file.ProjectReferences, ScriptingAssemblies.Core, "The editor host is driven by the IScriptLanguage contract of the core.");

		string[] offending = [.. file.ProjectReferences.Where(static reference => reference != ScriptingAssemblies.Core && reference != ScriptingAssemblies.Theming)];

		Assert.AreEqual(
			0,
			offending.Length,
			"The editor host may reference the core and the theming project (the editor colours contributor, plan R9 decision D22) and no other scripting or studio project (not the studio, a language or the engines): " + Join(offending));
	}

	[TestMethod]
	public void EditorHost_ProjectFile_ReferencesNoLegacyTextMatePackage()
	{
		ProjectFile file = ScriptingProjects.ReadProjectFile(ScriptingAssemblies.EditorHost);

		string[] offending = [.. file.Packages.Where(static package => package.StartsWith("TextMateSharp", StringComparison.Ordinal) || package.StartsWith("AvalonDock", StringComparison.Ordinal))];

		Assert.AreEqual(0, offending.Length, "The editor host takes TextMate and docking through the CodeKit packages only: " + Join(offending));
	}

	[TestMethod]
	public void EditorHost_ResolvedProjects_IncludeNoStudioOrLanguageProject()
	{
		ProjectAssets assets = ScriptingProjects.ReadAssets(ScriptingAssemblies.EditorHost);

		string[] offending = [.. assets.Projects.Where(static project => s_studioNames.Contains(project, StringComparer.Ordinal)
			|| ScriptingAssemblies.Languages.Contains(project, StringComparer.Ordinal)
			|| project == ScriptingAssemblies.Engines
			|| project.StartsWith("TombIDE", StringComparison.Ordinal))];

		Assert.AreEqual(0, offending.Length, "The editor host resolves projects it must not depend on, directly or through another project: " + Join(offending));
		CollectionAssert.Contains(assets.Projects, ScriptingAssemblies.Core);
	}

	// Compiled references.

	[TestMethod]
	public void EditorHost_Assembly_DoesNotReferenceTheStudioOrALanguage()
	{
		Assembly host = OutputAssemblies.LoadEditorHost();
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(host)
			.Where(static name => s_studioNames.Contains(name, StringComparer.Ordinal)
				|| ScriptingAssemblies.Languages.Contains(name, StringComparer.Ordinal)
				|| name == ScriptingAssemblies.Engines
				|| name.StartsWith("TombIDE", StringComparison.Ordinal))];

		Assert.AreEqual(0, offending.Length, "TombLib.Scripting.Wpf must not reference the studio or a language: " + Join(offending));
	}

	[TestMethod]
	public void EditorHost_Assembly_ReferencesNoWindowsFormsAssembly()
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(OutputAssemblies.LoadEditorHost())
			.Where(static name => name.StartsWith("System.Windows.Forms", StringComparison.Ordinal) || (name.StartsWith("DarkUI", StringComparison.Ordinal) && name != "DarkUI.WPF"))];

		Assert.AreEqual(0, offending.Length, "The editor host is WPF only: " + Join(offending));
	}

	// Source.

	[TestMethod]
	public void EditorHost_Sources_NeverNameTheStudio()
	{
		string[] offending = [.. EnumerateHostSources()
			.Where(static file => s_studioNames.Any(name => SourceScanner.UsesQualifiedName(File.ReadAllText(file), name)))
			.Select(static file => Path.GetFileName(file))];

		Assert.AreEqual(0, offending.Length, "The editor host must not use the studio: " + Join(offending));
	}

	[TestMethod]
	public void EditorHost_Sources_NeverNameALanguageOrAnEngine()
	{
		string[] languageNamespaces = [.. ScriptingAssemblies.Languages, ScriptingAssemblies.Engines];

		string[] offending = [.. EnumerateHostSources()
			.Where(file => languageNamespaces.Any(name => SourceScanner.UsesQualifiedName(File.ReadAllText(file), name)))
			.Select(static file => Path.GetFileName(file))];

		Assert.AreEqual(0, offending.Length, "The editor host is generic: it knows no language and no engine: " + Join(offending));
	}

	// The tests of the host: new code too, so they never lean on the studio either.

	[TestMethod]
	public void EditorHostTests_ProjectFile_ReferencesNoStudioProject()
	{
		string[] offending = [.. ReadHostTestsProjectReferences().Where(static reference => s_studioNames.Contains(reference, StringComparer.Ordinal))];

		Assert.AreEqual(0, offending.Length, "The tests of the editor host must not reference the studio: " + Join(offending));
	}

	[TestMethod]
	public void EditorHostTests_Sources_NeverNameTheStudio()
	{
		string[] offending = [.. EnumerateHostTestSources()
			.Where(static file => s_studioNames.Any(name => SourceScanner.UsesQualifiedName(File.ReadAllText(file), name)))
			.Select(static file => Path.GetFileName(file))];

		Assert.AreEqual(0, offending.Length, "The tests of the editor host must not use the studio: " + Join(offending));
	}

	// The scanner these rules stand on.

	[DataTestMethod]
	[DataRow("using TombLib.Scripting.UI;", true)]
	[DataRow("using TombLib.Scripting.UI.Bases;", true)]
	[DataRow("var x = TombLib.Scripting.UI.Bases.TextEditorBase.Foo;", true)]
	[DataRow("// using TombLib.Scripting.UI;", false)]
	[DataRow("var name = \"TombLib.Scripting.UI\";", false)]
	[DataRow("using Other.TombLib.Scripting.UI;", false)]
	[DataRow("using TombLib.Scripting;", false)]
	[DataRow("using TombLib.Scripting.Wpf;", false)]
	public void SourceScanner_FindsAQualifiedNameInCodeOnly(string source, bool expected)
		=> Assert.AreEqual(expected, SourceScanner.UsesQualifiedName(source, "TombLib.Scripting.UI"));

	private static IEnumerable<string> EnumerateHostSources()
	{
		string folder = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombLib", ScriptingAssemblies.EditorHost);
		string[] sources = [.. SourceScanner.EnumerateSources(folder)];

		Assert.IsTrue(sources.Length > 0, "The editor host has no source to scan.");

		return sources;
	}

	private static IEnumerable<string> EnumerateHostTestSources()
	{
		string[] sources = [.. SourceScanner.EnumerateSources(GetHostTestsFolder())];

		Assert.IsTrue(sources.Length > 0, "The tests of the editor host have no source to scan.");

		return sources;
	}

	private static string[] ReadHostTestsProjectReferences()
	{
		string project = Path.Combine(GetHostTestsFolder(), ScriptingAssemblies.EditorHostTests + ".csproj");

		return [.. XDocument.Load(project).Descendants()
			.Where(static element => element.Name.LocalName == "ProjectReference")
			.Select(static element => element.Attribute("Include")?.Value)
			.OfType<string>()
			.Select(static include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))];
	}

	private static string GetHostTestsFolder()
		=> Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "Tests", ScriptingAssemblies.EditorHostTests);

	private static string Join(string[] names)
		=> string.Join(", ", names);
}
