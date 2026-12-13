using System.Reflection;
using TombLib.Scripting.Tests.Architecture;

namespace TombIDE.Core.Tests.Architecture;

/// <summary>
/// The architecture of the new TombIDE projects (rewrite plan, step 0.6 and section 2). The rules read the project files, the sources (as syntax, through the
/// <c>SourceScanner</c> of the studio architecture tests) and the compiled assemblies, so they hold from the first line of code in the new projects.
/// <para>
/// UI-free is not a property of the target framework: Core and Presentation are net10.0-windows like TombLib. When TombLib is referenced (phase 1), WPF and
/// WinForms types become reachable through it, and the source scan below is the guard; the project file and assembly rules look at the own references of
/// each project, not at the ones that TombLib brings along.
/// </para>
/// </summary>
[TestClass]
public class NewProjectsArchitectureTests
{
	// Assemblies and packages of the UI frameworks and of the UI libraries of the repository.
	private static readonly string[] s_uiAssemblies =
	[
		"PresentationFramework", "PresentationCore", "WindowsBase", "System.Windows.Forms", "System.Xaml", "UIAutomationClient", "UIAutomationTypes",
		"DarkUI", "DarkUI.WPF", "TombLib.Forms", "TombLib.WPF"
	];

	// The legacy TombIDE projects, by assembly name.
	private static readonly string[] s_legacyAssemblies = ["TombIDE", "TombIDE.Shared", "TombIDE.ProjectMaster"];

	public static IEnumerable<object[]> UiFreeProjects
		=> NewProjects.UiFree.Select(static project => new object[] { project });

	public static IEnumerable<object[]> AppProjects
		=> NewProjects.App.Select(static project => new object[] { project });

	[TestMethod]
	[DynamicData(nameof(AppProjects))]
	public void TheProjectsAndTheirSourcesAreWhereTheRulesLook(string project)
	{
		// A rule over an empty or missing folder passes for the wrong reason, so the rules start by proving that they are looking at the project.
		Assert.IsTrue(File.Exists(NewProjects.ProjectFileOf(project)), project);
		Assert.IsTrue(Directory.Exists(NewProjects.FolderOf(project)), project);
	}

	[TestMethod]
	[DynamicData(nameof(UiFreeProjects))]
	public void AUiFreeProjectUsesNoUiFrameworkNamespace(string project)
	{
		var findings = new List<string>();

		foreach ((string path, string source) in NewProjects.SourcesOf(project))
			findings.AddRange(SourceScanner.FindUiFrameworkUses(source).Select(name => path + ": " + name));

		CollectionAssert.AreEqual(Array.Empty<string>(), findings, project + " must not use WPF or WinForms namespaces");
	}

	[TestMethod]
	[DynamicData(nameof(UiFreeProjects))]
	public void AUiFreeProjectDoesNotEnableWpfOrWinFormsInItsProjectFile(string project)
	{
		string projectFile = NewProjects.ProjectFileOf(project);

		Assert.IsFalse(NewProjects.IsSet(projectFile, "UseWPF"), "UseWPF");
		Assert.IsFalse(NewProjects.IsSet(projectFile, "UseWindowsForms"), "UseWindowsForms");
		Assert.AreEqual(0, NewProjects.ItemsOf(projectFile, "FrameworkReference").Count, "FrameworkReference");
		Assert.AreEqual(0, NewProjects.ItemsOf(projectFile, "Reference").Count, "Reference");
	}

	[TestMethod]
	[DynamicData(nameof(UiFreeProjects))]
	public void AUiFreeProjectReferencesNoUiProjectOrPackage(string project)
	{
		string projectFile = NewProjects.ProjectFileOf(project);
		IEnumerable<string> references = NewProjects.ProjectReferencesOf(projectFile)
			.Concat(NewProjects.ItemsOf(projectFile, "PackageReference"));

		string[] offending = [.. references.Where(IsUiLibrary)];

		CollectionAssert.AreEqual(Array.Empty<string>(), offending, project);
	}

	[TestMethod]
	[DynamicData(nameof(UiFreeProjects))]
	public void ACompiledUiFreeAssemblyReferencesNoUiAssembly(string project)
	{
		string path = Path.Combine(AppContext.BaseDirectory, project + ".dll");

		Assert.IsTrue(File.Exists(path), "The assembly was not copied next to the tests: " + path);

		string[] referenced = [.. Assembly.LoadFrom(path).GetReferencedAssemblies().Select(static name => name.Name ?? string.Empty)];

		CollectionAssert.AreEqual(Array.Empty<string>(), referenced.Where(name => s_uiAssemblies.Contains(name)).ToArray(), project + " references a UI assembly");
	}

	[TestMethod]
	public void TheLayersReferenceEachOtherInOneDirection()
	{
		// Core reads .prj2 files and makes the TEN API stubs, which TombLib and LuaApiBuilder do (plan section 2), and applies the rule of the .tide state folder of TombLib.Scripting; it references no project of the app, and no UI library (the next rules).
		string[] coreReferences = [.. NewProjects.ProjectReferencesOf(NewProjects.ProjectFileOf(NewProjects.Core))];

		CollectionAssert.AreEquivalent(new[] { "TombLib", "LuaApiBuilder", "TombLib.Scripting" }, coreReferences, "Core references TombLib, LuaApiBuilder and TombLib.Scripting (the .tide rule; UI-free) and no project of the app");
		CollectionAssert.AreEqual(new[] { NewProjects.Core }, NewProjects.ProjectReferencesOf(NewProjects.ProjectFileOf(NewProjects.Presentation)).ToArray(), "Presentation references Core only");

		// The app is the one layer that has a UI: besides the layers below it, it references the UI libraries that the other applications of the repository share (the DarkUI
		// theme, the icons, TombLib.WPF with the dialogs and the localization, TombLib.Updates with the updater of the suite), and the libraries of the host that are free of UI types.
		string[] wpfReferences = [.. NewProjects.ProjectReferencesOf(NewProjects.ProjectFileOf(NewProjects.Wpf))];
		string[] allowed = [NewProjects.Core, NewProjects.Presentation, "DarkUI.WPF", "TombLib.Icons", "TombLib.WPF", "TombLib.Updates", "TombLib", "TombLib.Workbench", "TombLib.Workbench.Wpf", "TombIDE.ScriptingStudio", "TombIDE.ScriptingStudio.Hosting"];

		CollectionAssert.IsSubsetOf(wpfReferences, allowed, "Wpf references the layers below it, the shared WPF libraries and the Scripting Studio with its hosting contract only");
		CollectionAssert.IsSubsetOf(new[] { NewProjects.Core, NewProjects.Presentation }, wpfReferences, "Wpf builds on both layers");
	}

	[TestMethod]
	public void TheNewProjectsNeverReferenceTheLegacyTombIdeProjects()
	{
		string[] projectFiles = [.. NewProjects.App.Select(NewProjects.ProjectFileOf), NewProjects.TestProjectFile];

		foreach (string projectFile in projectFiles)
		{
			string[] offending = [.. NewProjects.ProjectReferencesOf(projectFile).Where(reference => s_legacyAssemblies.Contains(reference))];

			CollectionAssert.AreEqual(Array.Empty<string>(), offending, Path.GetFileName(projectFile));
		}
	}

	[TestMethod]
	[DynamicData(nameof(AppProjects))]
	public void TheSourcesOfTheNewProjectsUseNoNamespaceOfTheLegacyTombIdeProjects(string project)
	{
		var findings = new List<string>();

		foreach ((string path, string source) in NewProjects.SourcesOf(project))
			findings.AddRange(SourceScanner.FindLegacyTombIdeUses(source).Select(name => path + ": " + name));

		CollectionAssert.AreEqual(Array.Empty<string>(), findings, project);
	}

	[TestMethod]
	[DynamicData(nameof(UiFreeProjects))]
	public void ACompiledNewAssemblyReferencesNoLegacyTombIdeAssembly(string project)
	{
		string path = Path.Combine(AppContext.BaseDirectory, project + ".dll");

		string[] referenced = [.. Assembly.LoadFrom(path).GetReferencedAssemblies().Select(static name => name.Name ?? string.Empty)];

		CollectionAssert.AreEqual(Array.Empty<string>(), referenced.Where(name => s_legacyAssemblies.Contains(name)).ToArray(), project);
	}

	[TestMethod]
	[DynamicData(nameof(AppProjects))]
	public void NothingOutsideTheEnginesFolderBranchesOnAnEngine(string project)
	{
		// The engine catalog and the quirk services live in the Engines folder of Core (plan section 2). Everything else asks the engine definition
		// (what it supports), never which engine it is.
		var findings = new List<string>();

		foreach ((string path, string source) in NewProjects.SourcesOf(project))
		{
			if (NewProjects.IsEngineCatalogFile(project, path))
				continue;

			findings.AddRange(SourceScanner.FindEngineBranching(source).Select(finding => path + ": " + finding));
		}

		Assert.AreEqual(0, findings.Count, project + " branches on an engine outside the Engines folder:" + Environment.NewLine + string.Join(Environment.NewLine, findings));
	}

	[TestMethod]
	[DynamicData(nameof(AppProjects))]
	public void NothingOutsideTheEnginesFolderNamesAnEngineId(string project)
	{
		// The ids are the keys of the catalog: outside of it an id is only ever passed to Get or TryGet. A table keyed by id, or a constant that is compared later, is a
		// switch on the engine written as data.
		var findings = new List<string>();

		foreach ((string path, string source) in NewProjects.SourcesOf(project))
		{
			if (NewProjects.IsEngineCatalogFile(project, path))
				continue;

			findings.AddRange(SourceScanner.FindEngineIdUses(source).Select(finding => path + ": " + finding));
		}

		Assert.AreEqual(0, findings.Count, project + " names an engine id outside the Engines folder:" + Environment.NewLine + string.Join(Environment.NewLine, findings));
	}

	public static IEnumerable<object[]> StudioProjects
		=> NewProjects.Studio.Select(static project => new object[] { project });

	// The places where the studio branches on an engine today, as the number of findings in each file. The studio is reused as is (plan section 2), and its languages and features are per engine;
	// a new branch must go through the engine data or the studio's engine services, or be added here on purpose with the reason in review.
	private static readonly Dictionary<string, int> s_studioEngineBranches = new(StringComparer.OrdinalIgnoreCase)
	{
		// The options of the NG Center compiler apply to the profile of one engine only (the temporary compiler switch).
		["TombIDE.ScriptingStudio/Settings/OptionsService.cs"] = 3
	};

	[TestMethod]
	[DynamicData(nameof(StudioProjects))]
	public void TheStudioBranchesOnAnEngineOnlyWhereItAlreadyDid(string project)
	{
		Assert.IsTrue(Directory.Exists(NewProjects.FolderOf(project)), project);

		var findings = new List<string>();

		foreach (IGrouping<string, string> file in NewProjects.SourcesOf(project)
			.SelectMany(static pair => SourceScanner.FindEngineBranching(pair.Source).Select(finding => (pair.RelativePath, Finding: finding)))
			.GroupBy(static pair => pair.RelativePath, static pair => pair.Finding, StringComparer.OrdinalIgnoreCase))
		{
			string key = project + "/" + file.Key.Replace('\\', '/');
			int allowed = s_studioEngineBranches.GetValueOrDefault(key);

			if (file.Count() > allowed)
				findings.Add("[\"" + key + "\"] = " + file.Count() + ", // " + string.Join(" | ", file));
		}

		Assert.AreEqual(0, findings.Count, project + " branches on an engine in new places:" + Environment.NewLine + string.Join(Environment.NewLine, findings));
	}

	[TestMethod]
	[DynamicData(nameof(UiFreeProjects))]
	public void NoActiveProjectSingletonExists(string project)
	{
		// Core and Presentation services take the session or the project as input; only the shell holds the pointer to the front session (plan section 2).
		var findings = new List<string>();

		foreach ((string path, string source) in NewProjects.SourcesOf(project))
			findings.AddRange(SourceScanner.FindAmbientProjectState(source).Select(finding => path + ": " + finding));

		Assert.AreEqual(0, findings.Count, project + " has static project or session state:" + Environment.NewLine + string.Join(Environment.NewLine, findings));
	}

	[TestMethod]
	[DataRow("TombIDE.Core", @"Engines\BuiltInEngines.cs", true)]
	[DataRow("TombIDE.Core", "Engines/EngineCatalog.cs", true)]
	[DataRow("TombIDE.Core", @"Engines\Sub\Quirk.cs", true)]
	[DataRow("TombIDE.Core", @"Projects\Engines\Quirk.cs", false)]
	[DataRow("TombIDE.Core", @"ProjectSetup\Engines\Quirk.cs", false)]
	[DataRow("TombIDE.Core", @"Engines.cs", false)]
	[DataRow("TombIDE.Core", @"EnginesExtra\Quirk.cs", false)]
	[DataRow("TombIDE.Core", @"engines\Quirk.cs", false)]
	[DataRow("TombIDE.Core", @"Projects\Project.cs", false)]
	[DataRow("TombIDE.Presentation", @"Engines\Quirk.cs", false)]
	[DataRow("TombIDE.Presentation", @"StartPage\Engines\Quirk.cs", false)]
	[DataRow("TombIDE.Wpf", @"Engines\Quirk.cs", false)]
	public void OnlyTheEnginesFolderOfCoreIsExemptFromTheEngineRules(string project, string relativePath, bool expected)
	{
		Assert.AreEqual(expected, NewProjects.IsEngineCatalogFile(project, relativePath), project + " " + relativePath);
	}

	private static bool IsUiLibrary(string reference)
	{
		string name = Path.GetFileNameWithoutExtension(reference.Replace('\\', '/'));

		return s_uiAssemblies.Contains(name, StringComparer.OrdinalIgnoreCase)
			|| name.EndsWith(".Wpf", StringComparison.OrdinalIgnoreCase)
			|| name.EndsWith(".WPF", StringComparison.OrdinalIgnoreCase)
			|| name.StartsWith("Microsoft.WindowsDesktop", StringComparison.OrdinalIgnoreCase);
	}
}
