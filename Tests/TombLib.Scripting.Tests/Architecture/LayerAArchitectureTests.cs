using System.Reflection;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the Layer A rules of the target layering (plan section 2.1): <c>TombLib.Scripting</c>, the language
/// libraries and <c>TombLib.Scripting.Engines</c> are UI-free <c>net8.0</c> libraries that reference only the allowed
/// packages, with the direction core, language, engines. The rules look at the compiled references and also at the
/// project file and the restore result, because the compiled references list only what the code uses. <c>TombLib.Scripting.UI</c>
/// and the current WPF studio are exempt until they are deleted at the end of phase 5 (T23). Rules that a later phase
/// satisfies are ignored with the phase and the reason.
/// </summary>
[TestClass]
public class LayerAArchitectureTests
{
	private const string Phase2 = "Phase 2: the language libraries are split into UI-free libraries and move to net8.0.";
	private const string Phase2Packages = Phase2
		+ " Their packages then follow section 2.1: NLog leaves through the ILogger bridge (T42), NCalc is allowed for ClassicScript"
		+ " only (until T48 stage B) and Nickelony.Toolkit.ColorSpaces leaves with the regex highlighting (D2).";
	private const string Phase2Engines = "Phase 2: TombLib.Scripting.Engines is created (and referenced by this test project).";

	// Classification.

	[TestMethod]
	public void EveryScriptingProject_IsClassifiedSoNoProjectEscapesTheRules()
	{
		string[] known =
		[
			ScriptingAssemblies.Core,
			ScriptingAssemblies.Engines,
			ScriptingAssemblies.EditorHost,
			.. ScriptingAssemblies.Languages,
			.. ScriptingAssemblies.Exempt
		];

		string[] unclassified = [.. ScriptingProjects.Discover().Where(project => !known.Contains(project, StringComparer.Ordinal))];

		Assert.AreEqual(
			0,
			unclassified.Length,
			"A new TombLib.Scripting* project must be classified in ScriptingAssemblies (core, language, engines, editor host or exempt): "
			+ string.Join(", ", unclassified));
	}

	[TestMethod]
	public void LayerAProjectsThatExist_AreDiscoveredFromTheRepository()
	{
		string[] discovered = ScriptingProjects.Discover();
		string[] required = [ScriptingAssemblies.Core, .. ScriptingAssemblies.Languages];

		foreach (string project in required)
			CollectionAssert.Contains(discovered, project);

		foreach (string exempt in ScriptingAssemblies.Exempt.Where(static name => name.StartsWith("TombLib.", StringComparison.Ordinal)))
			CollectionAssert.Contains(discovered, exempt, "The legacy exemption names a project that no longer exists; remove it.");
	}

	// Core.

	[TestMethod]
	public void Core_TargetsNet8WithoutWindows()
		=> Assert.IsFalse(ScriptingAssemblies.IsWindowsTargeted(Assembly.Load(ScriptingAssemblies.Core)), "TombLib.Scripting must target net8.0.");

	[TestMethod]
	public void Core_ProjectFile_TargetsNet8AndSwitchesNoUiFrameworkOn()
		=> AssertProjectFileIsUiFree(ScriptingAssemblies.Core);

	[TestMethod]
	public void Core_ProjectFile_ReferencesOnlyAllowedPackagesAndNoProject()
		=> AssertProjectFileReferencesOnlyAllowed(ScriptingAssemblies.Core);

	[TestMethod]
	public void Core_ResolvedPackages_IncludeNoUiPackage()
		=> AssertResolvedPackagesAreUiFree(ScriptingAssemblies.Core);

	[TestMethod]
	public void Core_DoesNotReferenceUiOrHostAssemblies()
		=> AssertNoForbiddenReferences(ScriptingAssemblies.Core);

	[TestMethod]
	public void Core_OnlyReferencesAllowedAssemblies()
		=> AssertOnlyAllowedReferences(ScriptingAssemblies.Core);

	[TestMethod]
	public void Core_ReferencesNoOtherScriptingProject()
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(Assembly.Load(ScriptingAssemblies.Core))
			.Where(static name => name.StartsWith("TombLib.Scripting.", StringComparison.Ordinal))];

		Assert.AreEqual(0, offending.Length, "TombLib.Scripting is the sink of the layering: " + string.Join(", ", offending));
	}

	[TestMethod]
	public void FrameworkIsOnlyTheSharedRuntime_NotTheWindowsDesktopOrOtherSystemPackages()
	{
		Assert.IsTrue(ScriptingAssemblies.IsFramework("System.Runtime"));
		Assert.IsTrue(ScriptingAssemblies.IsFramework("System.Text.Json"));
		Assert.IsTrue(ScriptingAssemblies.IsFramework("netstandard"));

		foreach (string notFramework in new[] { "System.Drawing.Common", "System.Management", "System.Windows.Forms", "System.Windows.Presentation", "WindowsBase" })
			Assert.IsFalse(ScriptingAssemblies.IsFramework(notFramework), notFramework + " is not part of Microsoft.NETCore.App.");
	}

	// Languages.

	[TestMethod]
	public void Languages_DoNotReferenceEachOther()
	{
		foreach (string language in ScriptingAssemblies.Languages)
		{
			string[] siblings = [.. ScriptingAssemblies.GetReferencedNames(Assembly.Load(language))
				.Where(name => ScriptingAssemblies.Languages.Contains(name, StringComparer.Ordinal))];

			Assert.AreEqual(0, siblings.Length, $"{language} must not reference a sibling language: {string.Join(", ", siblings)}");
		}
	}

	[TestMethod]
	public void Languages_DoNotReferenceTheEnginesProject()
	{
		foreach (string language in ScriptingAssemblies.Languages)
		{
			Assert.IsFalse(
				ScriptingAssemblies.References(language, ScriptingAssemblies.Engines),
				$"{language} must not reference TombLib.Scripting.Engines: the direction is core, language, engines.");
		}
	}

	[TestMethod]
	public void Languages_DoNotCompileTheLinkedGlobalPathsFile()
	{
		// GlobalPaths.cs defines the internal DefaultPaths type. The language projects must not reintroduce the linked
		// compile item, so none of their assemblies may contain it.
		foreach (string language in ScriptingAssemblies.Languages)
			Assert.IsNull(Assembly.Load(language).GetType("DefaultPaths"), $"{language} must not compile the linked GlobalPaths.cs file.");
	}

	[TestMethod]
	public void LayerAndLegacyProjects_DoNotReferenceTheHostApplication()
	{
		// The legacy editor framework is read as metadata, so this project needs no reference to it (see LegacyAssemblies).
		Assembly[] assemblies =
		[
			Assembly.Load(ScriptingAssemblies.Core),
			LegacyAssemblies.LoadUi(),
			.. ScriptingAssemblies.Languages.Select(static language => Assembly.Load(language))
		];

		foreach (Assembly assembly in assemblies)
		{
			string[] hostReferences = [.. ScriptingAssemblies.GetReferencedNames(assembly)
				.Where(static name => name.StartsWith("TombIDE", StringComparison.Ordinal))];

			Assert.AreEqual(0, hostReferences.Length, $"{assembly.GetName().Name} must not reference the host application: {string.Join(", ", hostReferences)}");
		}
	}

	[DataTestMethod]
	[DataRow("TombLib.Scripting.ClassicScript")]
	[DataRow("TombLib.Scripting.GameFlowScript")]
	[DataRow("TombLib.Scripting.TRX")]
	[DataRow("TombLib.Scripting.Lua")]
	[Ignore(Phase2)]
	public void Language_TargetsNet8WithoutWindows(string language)
		=> Assert.IsFalse(ScriptingAssemblies.IsWindowsTargeted(Assembly.Load(language)), $"{language} must target net8.0.");

	[DataTestMethod]
	[DataRow("TombLib.Scripting.ClassicScript")]
	[DataRow("TombLib.Scripting.GameFlowScript")]
	[DataRow("TombLib.Scripting.TRX")]
	[DataRow("TombLib.Scripting.Lua")]
	[Ignore(Phase2)]
	public void Language_ProjectFile_TargetsNet8AndSwitchesNoUiFrameworkOn(string language)
		=> AssertProjectFileIsUiFree(language);

	[DataTestMethod]
	[DataRow("TombLib.Scripting.ClassicScript")]
	[DataRow("TombLib.Scripting.GameFlowScript")]
	[DataRow("TombLib.Scripting.TRX")]
	[DataRow("TombLib.Scripting.Lua")]
	[Ignore(Phase2Packages)]
	public void Language_ProjectFile_ReferencesOnlyAllowedPackagesAndTheCore(string language)
		=> AssertProjectFileReferencesOnlyAllowed(language);

	[DataTestMethod]
	[DataRow("TombLib.Scripting.ClassicScript")]
	[DataRow("TombLib.Scripting.GameFlowScript")]
	[DataRow("TombLib.Scripting.TRX")]
	[DataRow("TombLib.Scripting.Lua")]
	[Ignore(Phase2)]
	public void Language_ResolvedPackages_IncludeNoUiPackage(string language)
		=> AssertResolvedPackagesAreUiFree(language);

	[DataTestMethod]
	[DataRow("TombLib.Scripting.ClassicScript")]
	[DataRow("TombLib.Scripting.GameFlowScript")]
	[DataRow("TombLib.Scripting.TRX")]
	[DataRow("TombLib.Scripting.Lua")]
	[Ignore(Phase2)]
	public void Language_DoesNotReferenceUiOrHostAssemblies(string language)
		=> AssertNoForbiddenReferences(language);

	[DataTestMethod]
	[DataRow("TombLib.Scripting.ClassicScript")]
	[DataRow("TombLib.Scripting.GameFlowScript")]
	[DataRow("TombLib.Scripting.TRX")]
	[DataRow("TombLib.Scripting.Lua")]
	[Ignore(Phase2Packages)]
	public void Language_OnlyReferencesAllowedAssemblies(string language)
		=> AssertOnlyAllowedReferences(language);

	[DataTestMethod]
	[DataRow("TombLib.Scripting.ClassicScript")]
	[DataRow("TombLib.Scripting.GameFlowScript")]
	[DataRow("TombLib.Scripting.TRX")]
	[DataRow("TombLib.Scripting.Lua")]
	[Ignore("Phase 2: each language implements IScriptLanguage from the core.")]
	public void Language_ReferencesTheCore(string language)
		=> Assert.IsTrue(ScriptingAssemblies.References(language, ScriptingAssemblies.Core), $"{language} must reference TombLib.Scripting.");

	// Engines.

	[TestMethod]
	[Ignore(Phase2Engines)]
	public void Engines_TargetNet8WithoutWindows()
		=> Assert.IsFalse(ScriptingAssemblies.IsWindowsTargeted(Assembly.Load(ScriptingAssemblies.Engines)), "TombLib.Scripting.Engines must target net8.0.");

	[TestMethod]
	[Ignore(Phase2Engines)]
	public void Engines_ProjectFile_TargetsNet8AndSwitchesNoUiFrameworkOn()
		=> AssertProjectFileIsUiFree(ScriptingAssemblies.Engines);

	[TestMethod]
	[Ignore(Phase2Engines)]
	public void Engines_ProjectFile_ReferencesOnlyAllowedPackagesAndTheScriptingProjects()
		=> AssertProjectFileReferencesOnlyAllowed(ScriptingAssemblies.Engines);

	[TestMethod]
	[Ignore(Phase2Engines)]
	public void Engines_ResolvedPackages_IncludeNoUiPackage()
		=> AssertResolvedPackagesAreUiFree(ScriptingAssemblies.Engines);

	[TestMethod]
	[Ignore(Phase2Engines)]
	public void Engines_DoNotReferenceUiOrHostAssemblies()
		=> AssertNoForbiddenReferences(ScriptingAssemblies.Engines);

	[TestMethod]
	[Ignore(Phase2Engines)]
	public void Engines_OnlyReferenceAllowedAssemblies()
		=> AssertOnlyAllowedReferences(ScriptingAssemblies.Engines);

	[TestMethod]
	[Ignore(Phase2Engines)]
	public void Engines_ReferenceTheCoreAndEveryLanguage()
	{
		string[] expected = [ScriptingAssemblies.Core, .. ScriptingAssemblies.Languages];

		foreach (string assembly in expected)
		{
			bool referenced = ScriptingAssemblies.References(ScriptingAssemblies.Engines, assembly);

			Assert.IsTrue(referenced, $"TombLib.Scripting.Engines must reference {assembly}.");
		}
	}

	// Shared checks.

	private static void AssertProjectFileIsUiFree(string project)
	{
		ProjectFile file = ScriptingProjects.ReadProjectFile(project);

		CollectionAssert.AreEqual(new[] { "net8.0" }, file.TargetFrameworks, $"{project} must set <TargetFramework>net8.0</TargetFramework> explicitly (the repository default is net8.0-windows).");
		Assert.IsFalse(file.UsesWpf, $"{project} must not set UseWPF.");
		Assert.IsFalse(file.UsesWindowsForms, $"{project} must not set UseWindowsForms.");
	}

	private static void AssertProjectFileReferencesOnlyAllowed(string project)
	{
		ProjectFile file = ScriptingProjects.ReadProjectFile(project);

		string[] packages = [.. file.Packages.Where(package => !ScriptingAssemblies.IsAllowedInLayerA(project, package))];
		string[] projects = [.. file.ProjectReferences.Where(reference => !ScriptingAssemblies.IsAllowedInLayerA(project, reference))];

		Assert.AreEqual(0, packages.Length, $"{project} references packages outside the Layer A list of section 2.1: {string.Join(", ", packages)}");
		Assert.AreEqual(0, projects.Length, $"{project} references projects outside its layer: {string.Join(", ", projects)}");
	}

	private static void AssertResolvedPackagesAreUiFree(string project)
	{
		ProjectAssets assets = ScriptingProjects.ReadAssets(project);

		string[] packages = [.. assets.Packages
			.Where(static package => ScriptingAssemblies.ForbiddenPackageFragments.Any(fragment => package.Contains(fragment, StringComparison.OrdinalIgnoreCase)))];
		string[] frameworks = [.. assets.FrameworkReferences.Where(static name => name.StartsWith("Microsoft.WindowsDesktop", StringComparison.Ordinal))];

		Assert.AreEqual(0, packages.Length, $"{project} resolves UI or host packages, directly or through another package: {Join(packages)}");
		Assert.AreEqual(0, frameworks.Length, $"{project} references the Windows desktop framework: {Join(frameworks)}");
	}

	private static void AssertNoForbiddenReferences(string assemblyName)
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(Assembly.Load(assemblyName))
			.Where(static name => ScriptingAssemblies.ForbiddenInLayerA.Contains(name, StringComparer.Ordinal))];

		Assert.AreEqual(0, offending.Length, $"{assemblyName} is Layer A and must not reference UI or host assemblies: {Join(offending)}");
	}

	private static void AssertOnlyAllowedReferences(string assemblyName)
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(Assembly.Load(assemblyName))
			.Where(name => !ScriptingAssemblies.IsAllowedInLayerA(assemblyName, name))];

		Assert.AreEqual(0, offending.Length, $"{assemblyName} references assemblies outside the Layer A list of section 2.1: {Join(offending)}");
	}

	private static string Join(string[] names)
		=> string.Join(", ", names);
}
