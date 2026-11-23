using System.Text.Json;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the host-facing rules of plan sections 2.5, 2.7 and 7: only one adapter reads the project model, no module
/// branches on the game version, and ProjectMaster reaches scripting through ClassicScript alone. The current WPF studio
/// is exempt until it is deleted (T23); the rules that concern the new studio scan its folder. The scans are
/// syntax-aware (<see cref="SourceScanner"/>), and they target <c>TombIDE.ScriptingStudio.Next</c> while the new studio is
/// built beside the old one (T1), then <c>TombIDE.ScriptingStudio</c> after the rename.
/// </summary>
[TestClass]
public class StudioArchitectureTests
{
	// Files of the new studio that may name the engine of a project (TRVersion) or read the project model: the workspace factory and the
	// profile catalog, plus the host folder (plan section 2.7). The adapter over the project model itself (IGameProject) is in TombIDE, on the
	// host side of the hosting contract, so no file of the studio reads it and the studio does not reference TombIDE.Shared at all.
	private static readonly string[] s_adapterPaths =
	[
		"Composition/ScriptWorkspaceFactory.cs",
		"Composition/ScriptEngineProfileCatalog.cs",
		"Hosting/"
	];

	[TestMethod]
	public void ProjectMaster_ReferencesOnlyClassicScriptOfTheScriptingProjects()
	{
		string root = ScriptingAssemblies.FindRepositoryRoot();
		string projectFile = Path.Combine(root, "TombIDE", "TombIDE.ProjectMaster", "TombIDE.ProjectMaster.csproj");
		string[] scriptingReferences = [.. File.ReadAllLines(projectFile)
			.Where(static line => line.Contains("<ProjectReference", StringComparison.Ordinal))
			.Where(static line => line.Contains("TombLib.Scripting", StringComparison.Ordinal))];

		Assert.AreEqual(1, scriptingReferences.Length, "ProjectMaster may reference one scripting project: " + string.Join(" ", scriptingReferences));
		StringAssert.Contains(scriptingReferences[0], "TombLib.Scripting.ClassicScript.csproj");
	}

	[TestMethod]
	public void ProjectMaster_ResolvesNoWpfScriptingAssemblies()
	{
		// The restore result lists every project and package ProjectMaster resolves, the transitive ones included.
		string assets = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombIDE", "TombIDE.ProjectMaster", "obj", "project.assets.json");

		using JsonDocument document = JsonDocument.Parse(File.ReadAllText(assets));
		string[] libraries = [.. document.RootElement.GetProperty("libraries").EnumerateObject().Select(static library => library.Name[..library.Name.IndexOf('/')])];

		string[] wpfScripting = [.. libraries.Where(static name => name == "TombLib.Scripting.UI"
			|| name == "AvalonEdit"
			|| name.StartsWith("TextMateSharp", StringComparison.Ordinal)
			|| (name.StartsWith("Nickelony.", StringComparison.Ordinal) && name.EndsWith(".Wpf", StringComparison.Ordinal)))];

		Assert.AreEqual(0, wpfScripting.Length, "ProjectMaster resolves WPF scripting assemblies: " + string.Join(", ", wpfScripting));
		CollectionAssert.Contains(libraries, "TombLib.Scripting.ClassicScript");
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
		// builds on never reach TombIDE.Shared, ProjectMaster or the old studio (T27).
		string tombIde = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombIDE");

		foreach (string project in new[] { Path.GetFileName(FindNewStudio()), "TombIDE.ScriptingStudio.Hosting" })
		{
			string assets = Path.Combine(tombIde, project, "obj", "project.assets.json");

			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(assets));
			string[] libraries = [.. document.RootElement.GetProperty("libraries").EnumerateObject().Select(static library => library.Name[..library.Name.IndexOf('/')])];
			string[] legacy = [.. libraries.Where(static name => name is "TombIDE.Shared" or "TombIDE.ProjectMaster" or "TombIDE.ScriptingStudio" or "TombLib.Scripting.UI")];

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
		string next = Path.Combine(tombIde, ScriptingAssemblies.LegacyStudio + ".Next");

		// While the new studio is built beside the old one (T1) it is the .Next project; after the rename it is the studio
		// project that holds the workspace factory.
		if (Directory.Exists(next))
			return next;

		string renamed = Path.Combine(tombIde, ScriptingAssemblies.LegacyStudio);

		return File.Exists(Path.Combine(renamed, "Composition", "ScriptWorkspaceFactory.cs"))
			? renamed
			: throw new DirectoryNotFoundException("The new studio project does not exist yet: " + next);
	}

	private static bool IsAdapterFile(string relativePath)
	{
		string normalized = relativePath.Replace(Path.DirectorySeparatorChar, '/');

		return s_adapterPaths.Any(path => normalized.StartsWith(path, StringComparison.OrdinalIgnoreCase));
	}
}
