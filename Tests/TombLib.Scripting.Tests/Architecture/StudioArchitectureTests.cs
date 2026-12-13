using System.Text.Json;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the host-facing rules of plan sections 2.5, 2.7 and 7: only one adapter reads the project model, no module
/// branches on the game version, and ProjectMaster reaches scripting through IrisScript alone. The rules that concern the studio
/// scan its folder, <c>TombIDE/TombIDE.ScriptingStudio</c>. The scans are syntax-aware (<see cref="SourceScanner"/>).
/// </summary>
[TestClass]
public class StudioArchitectureTests
{
	// Files of the new studio that may read the project model: the host folder only (plan section 2.7). The contract carries an engine id and a script profile id since step 8.1, so the
	// workspace factory and the profile catalog no longer name the engine of a project (TRVersion), and the adapters over a project model (IGameProject, ProjectSession) are on the host
	// side of the hosting contract: no file of the studio reads them and the studio does not reference TombIDE.Shared at all.
	private static readonly string[] s_adapterPaths =
	[
		"Hosting/"
	];

	[TestMethod]
	public void ProjectMaster_ReferencesOnlyIrisScriptOfTheScriptingProjects()
	{
		string root = ScriptingAssemblies.FindRepositoryRoot();
		string projectFile = Path.Combine(root, "TombIDE", "TombIDE.ProjectMaster", "TombIDE.ProjectMaster.csproj");
		string[] scriptingReferences = [.. File.ReadAllLines(projectFile)
			.Where(static line => line.Contains("<ProjectReference", StringComparison.Ordinal))
			.Where(static line => line.Contains("TombLib.Scripting", StringComparison.Ordinal))];

		Assert.AreEqual(1, scriptingReferences.Length, "ProjectMaster may reference one scripting project: " + string.Join(" ", scriptingReferences));
		StringAssert.Contains(scriptingReferences[0], "TombLib.Scripting.IrisScript.csproj");
	}

	[TestMethod]
	public void ProjectMaster_ResolvesNoWpfScriptingAssemblies()
	{
		// The restore result lists every project and package ProjectMaster resolves, the transitive ones included.
		string assets = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombIDE", "TombIDE.ProjectMaster", "obj", "project.assets.json");

		using JsonDocument document = JsonDocument.Parse(File.ReadAllText(assets));
		string[] libraries = [.. document.RootElement.GetProperty("libraries").EnumerateObject().Select(static library => library.Name[..library.Name.IndexOf('/')])];

		// The dialog host of TombLib.WPF (Dialogs, Modal, the color picker that its color dialog hosts, the localization that its dialogs and its
		// LocalizeExtension read, the spaced panels that the dialog footer of DarkUI.WPF lays out with, and the packages they draw on) is no scripting assembly,
		// and every application that shows an editor dialog resolves it.
		string[] dialogHost = ["Nickelony.Toolkit.ColorPicker.Wpf", "Nickelony.Toolkit.Dialogs.Wpf", "Nickelony.Toolkit.Localization.Wpf", "Nickelony.Toolkit.Modal.Wpf", "Nickelony.Toolkit.SpacedPanels.Wpf", "Nickelony.Toolkit.Theming.Wpf", "Nickelony.Toolkit.Windowing.Wpf"];

		string[] wpfScripting = [.. libraries.Where(name => name == "AvalonEdit"
			|| name.StartsWith("TextMateSharp", StringComparison.Ordinal)
			|| (name.StartsWith("Nickelony.", StringComparison.Ordinal) && name.EndsWith(".Wpf", StringComparison.Ordinal) && !dialogHost.Contains(name)))];

		Assert.AreEqual(0, wpfScripting.Length, "ProjectMaster resolves WPF scripting assemblies: " + string.Join(", ", wpfScripting));
		CollectionAssert.Contains(libraries, "TombLib.Scripting.IrisScript");
	}

	[TestMethod]
	public void ProjectModelTypes_AreOnlyReadByTheWorkspaceFactoryCatalogAndHostingBoundary()
		=> AssertStudioFilesDoNotMatch(SourceScanner.UsesProjectModel, "the project model (TRVersion, IGameProject, .trproj, .trlvl)");

	[TestMethod]
	public void TombIdeShared_IsOnlyUsedByTheAdapterFiles()
		=> AssertStudioFilesDoNotMatch(SourceScanner.UsesTombIdeShared, "TombIDE.Shared");

	[TestMethod]
	public void LegacyHelpers_AreUsedByNoFileOfTheNewStudio()
	{
		// Script and language file paths come from engine profiles and layouts are studio-owned (plan T27): no IDE.Instance, PathHelper, GameVersionHelper, SharedMethods or
		// DefaultLayouts, not even in an adapter file.
		string studio = FindNewStudio();
		string[] offending = [.. SourceScanner.EnumerateSources(studio).Where(file => SourceScanner.UsesLegacyHelpers(File.ReadAllText(file))).Select(file => Path.GetRelativePath(studio, file))];

		Assert.AreEqual(0, offending.Length, "The new studio uses a legacy TombIDE.Shared helper: " + string.Join(", ", offending));
	}

	[TestMethod]
	public void NewStudio_ResolvesNothingOfTombIdeShared()
	{
		// The restore result lists every project and package the studio resolves, the transitive ones included. The studio and the hosting contract it
		// builds on never reach TombIDE.Shared or ProjectMaster, and the contract never reaches the studio (T27).
		string tombIde = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombIDE");

		foreach (string project in new[] { Path.GetFileName(FindNewStudio()), "TombIDE.ScriptingStudio.Hosting" })
		{
			string assets = Path.Combine(tombIde, project, "obj", "project.assets.json");

			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(assets));
			string[] libraries = [.. document.RootElement.GetProperty("libraries").EnumerateObject().Select(static library => library.Name[..library.Name.IndexOf('/')])];
			string[] legacy = [.. libraries.Where(static name => name is "TombIDE.Shared" or "TombIDE.ProjectMaster" or "TombIDE.ScriptingStudio")];

			Assert.AreEqual(0, legacy.Length, project + " resolves legacy projects: " + string.Join(", ", legacy));
		}
	}

	[TestMethod]
	[Ignore("Phase 6: the Lua module of the new studio is built; it is engine-agnostic (T32).")]
	public void LuaModule_ContainsNoEngineConstants()
	{
		// Only the studio's Lua module is scoped. The Lua library TombLib.Scripting.Lua keeps the TEN helpers and the
		// Gameflow.lua and Strings.lua writers, which are language helpers (plan 2.1, 2.2).
		string module = Path.Combine(FindNewStudio(), "Languages", "Lua");

		Assert.IsTrue(Directory.Exists(module), "The Lua module folder is missing: " + module);

		string[] offending = [.. SourceScanner.EnumerateSources(module).Where(static file => SourceScanner.UsesEngineConstants(File.ReadAllText(file)))];

		Assert.AreEqual(0, offending.Length, "The Lua module is engine-agnostic (T32): " + string.Join(", ", offending));
	}

	private static void AssertStudioFilesDoNotMatch(Func<string, bool> rule, string description)
	{
		string studio = FindNewStudio();
		string[] offending = [.. SourceScanner.EnumerateSources(studio)
			.Where(file => !IsAdapterFile(Path.GetRelativePath(studio, file)) && rule(File.ReadAllText(file)))
			.Select(file => Path.GetRelativePath(studio, file))];

		Assert.AreEqual(0, offending.Length, $"Only the adapter files may use {description}: {string.Join(", ", offending)}");
	}

	private static string FindNewStudio()
	{
		string tombIde = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombIDE");
		string studio = Path.Combine(tombIde, ScriptingAssemblies.Studio);

		return File.Exists(Path.Combine(studio, "Composition", "ScriptWorkspaceFactory.cs"))
			? studio
			: throw new DirectoryNotFoundException("The studio project does not exist: " + studio);
	}

	private static bool IsAdapterFile(string relativePath)
	{
		string normalized = relativePath.Replace(Path.DirectorySeparatorChar, '/');

		return s_adapterPaths.Any(path => normalized.StartsWith(path, StringComparison.OrdinalIgnoreCase));
	}
}
