using System.Text.RegularExpressions;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the host-facing rules of plan sections 2.5, 2.7 and 7: only one adapter reads the project model, no module
/// branches on the game version, and ProjectMaster reaches scripting through ClassicScript alone. The current WPF studio
/// is exempt until it is deleted (T23); the rules that concern the new studio are ignored until it exists.
/// </summary>
[TestClass]
public class StudioArchitectureTests
{
	private static readonly Regex s_projectModelPattern = new(@"\b(TRVersion|IGameProject|ILevelProject|TrprojFile)\b|\.trproj\b|\.trlvl\b");
	private static readonly Regex s_sharedUsingPattern = new(@"^\s*using\s+TombIDE\.Shared\b", RegexOptions.Multiline);
	private static readonly Regex s_engineConstantPattern = new(@"\b(TombEngine|TEN|TRX)\w*\b|""\.API""");

	// Files of the new studio that may read the project model or TombIDE.Shared: the one adapter, the profile catalog and the
	// hosting boundary (plan section 2.7).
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
	[Ignore("Phase 5: the new studio replaces the current WPF studio (T23), which reads the project model everywhere.")]
	public void ProjectModelTypes_AreOnlyReadByTheWorkspaceFactoryCatalogAndHostingBoundary()
		=> AssertStudioFilesDoNotMatch(s_projectModelPattern, "the project model (TRVersion, IGameProject, .trproj, .trlvl)");

	[TestMethod]
	[Ignore("Phase 5: the new studio replaces the current WPF studio (T23), which uses TombIDE.Shared everywhere.")]
	public void TombIdeShared_IsOnlyUsedByTheAdapterFiles()
		=> AssertStudioFilesDoNotMatch(s_sharedUsingPattern, "TombIDE.Shared");

	[TestMethod]
	[Ignore("Phase 6: the Lua module is built and the engine-specific Lua code moves out of the language project.")]
	public void LuaModule_ContainsNoEngineConstants()
	{
		string root = ScriptingAssemblies.FindRepositoryRoot();
		string[] folders =
		[
			Path.Combine(root, "TombLib", "TombLib.Scripting.Lua"),
			Path.Combine(root, "TombIDE", "TombIDE.ScriptingStudio", "Languages", "Lua")
		];

		string[] offending = [.. folders
			.Where(Directory.Exists)
			.SelectMany(EnumerateSources)
			.Where(file => s_engineConstantPattern.IsMatch(File.ReadAllText(file)))];

		Assert.AreEqual(0, offending.Length, "The Lua module is engine-agnostic (T32): " + string.Join(", ", offending));
	}

	private static void AssertStudioFilesDoNotMatch(Regex pattern, string description)
	{
		string studio = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombIDE", "TombIDE.ScriptingStudio");
		string[] offending = [.. EnumerateSources(studio)
			.Where(file => !IsAdapterFile(Path.GetRelativePath(studio, file)) && pattern.IsMatch(File.ReadAllText(file)))
			.Select(file => Path.GetRelativePath(studio, file))];

		Assert.AreEqual(0, offending.Length, $"Only the adapter files may use {description}: {string.Join(", ", offending)}");
	}

	private static bool IsAdapterFile(string relativePath)
	{
		string normalized = relativePath.Replace(Path.DirectorySeparatorChar, '/');

		return s_adapterPaths.Any(path => normalized.StartsWith(path, StringComparison.OrdinalIgnoreCase));
	}

	private static IEnumerable<string> EnumerateSources(string folder)
	{
		return Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
			.Where(static file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
				&& !file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal));
	}
}
