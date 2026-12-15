namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the host-facing rules: only the host folder reads the project model, and no module
/// branches on the game version. The rules that concern the studio scan its folder, <c>TombIDE/TombIDE.ScriptingStudio</c>. The scans are syntax-aware (<see cref="SourceScanner"/>).
/// </summary>
[TestClass]
public class StudioArchitectureTests
{
	// Files of the studio that may read the project model: the host folder only. The contract carries an engine id and a script profile id, so the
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
	public void LuaModule_ContainsNoEngineConstants()
	{
		// Only the studio's Lua module is scoped. The Lua library TombLib.Scripting.Lua keeps the TEN helpers and the
		// Gameflow.lua and Strings.lua writers, which are language helpers.
		string module = Path.Combine(FindNewStudio(), "Languages", "Lua");

		Assert.IsTrue(Directory.Exists(module), "The Lua module folder is missing: " + module);

		string[] offending = [.. SourceScanner.EnumerateSources(module).Where(static file => SourceScanner.UsesEngineConstants(File.ReadAllText(file)))];

		Assert.AreEqual(0, offending.Length, "The Lua module is engine-agnostic: " + string.Join(", ", offending));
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
