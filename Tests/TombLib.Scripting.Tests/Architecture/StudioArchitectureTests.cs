namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the host-facing rules of plan sections 2.5, 2.7 and 7: only one adapter reads the project model, no module
/// branches on the game version. The rules that concern the studio scan its folder, <c>TombIDE/TombIDE.ScriptingStudio</c>. The scans are syntax-aware (<see cref="SourceScanner"/>).
/// </summary>
[TestClass]
public class StudioArchitectureTests
{
	// Files of the new studio that may read the project model: the host folder only (plan section 2.7). The contract carries an engine id and a script profile id since step 8.1, so the
	// workspace factory and the profile catalog no longer name the engine of a project (TRVersion), and the adapters over a project model (IGameProject, ProjectSession) are on the host
	// side of the hosting contract: no file of the studio reads them.
	private static readonly string[] s_adapterPaths =
	[
		"Hosting/"
	];

	[TestMethod]
	public void ProjectModelTypes_AreOnlyReadByTheWorkspaceFactoryCatalogAndHostingBoundary()
		=> AssertStudioFilesDoNotMatch(SourceScanner.UsesProjectModel, "the project model (TRVersion, IGameProject, .trproj, .trlvl)");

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
