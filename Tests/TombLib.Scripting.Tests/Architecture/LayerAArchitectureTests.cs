namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the Layer A rules of the target layering (plan section 2.1): <c>TombLib.Scripting</c>, the language
/// libraries and <c>TombLib.Scripting.Engines</c> are UI-free <c>net8.0</c> libraries that reference only the allowed
/// packages, with the direction core, language, engines. <c>TombLib.Scripting.UI</c> and the current WPF studio are
/// exempt until they are deleted at the end of phase 5 (T23). Rules that a later phase satisfies are ignored with the
/// phase and the reason.
/// </summary>
[TestClass]
public class LayerAArchitectureTests
{
	private const string Phase2 = "Phase 2: the language libraries are split into UI-free libraries and move to net8.0.";

	// Core.

	[TestMethod]
	public void Core_TargetsNet8WithoutWindows()
		=> Assert.IsFalse(ScriptingAssemblies.IsWindowsTargeted(ScriptingAssemblies.Load(ScriptingAssemblies.Core)), "TombLib.Scripting must target net8.0, not net8.0-windows.");

	[TestMethod]
	public void Core_DoesNotReferenceUiOrHostAssemblies()
		=> AssertNoForbiddenReferences(ScriptingAssemblies.Core);

	[TestMethod]
	public void Core_OnlyReferencesAllowedPackages()
		=> AssertOnlyAllowedReferences(ScriptingAssemblies.Core);

	[TestMethod]
	public void Core_ReferencesNoOtherScriptingProject()
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(ScriptingAssemblies.Core))
			.Where(static name => name.StartsWith("TombLib.Scripting.", StringComparison.Ordinal))];

		Assert.AreEqual(0, offending.Length, "TombLib.Scripting is the sink of the layering: " + string.Join(", ", offending));
	}

	// Languages.

	[TestMethod]
	public void Languages_DoNotReferenceEachOther()
	{
		foreach (string language in ScriptingAssemblies.Languages)
		{
			string[] siblings = [.. ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(language))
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
				ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(language)).Contains(ScriptingAssemblies.Engines, StringComparer.Ordinal),
				$"{language} must not reference TombLib.Scripting.Engines: the direction is core, language, engines.");
		}
	}

	[TestMethod]
	public void Languages_DoNotCompileTheLinkedGlobalPathsFile()
	{
		// GlobalPaths.cs defines the internal DefaultPaths type. The language projects must not reintroduce the linked
		// compile item, so none of their assemblies may contain it.
		foreach (string language in ScriptingAssemblies.Languages)
			Assert.IsNull(ScriptingAssemblies.Load(language).GetType("DefaultPaths"), $"{language} must not compile the linked GlobalPaths.cs file.");
	}

	[TestMethod]
	public void LayerAndLegacyProjects_DoNotReferenceTheHostApplication()
	{
		string[] assemblies = [ScriptingAssemblies.Core, ScriptingAssemblies.LegacyUi, .. ScriptingAssemblies.Languages];

		foreach (string assembly in assemblies)
		{
			string[] hostReferences = [.. ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(assembly))
				.Where(static name => name.StartsWith("TombIDE", StringComparison.Ordinal))];

			Assert.AreEqual(0, hostReferences.Length, $"{assembly} must not reference the host application: {string.Join(", ", hostReferences)}");
		}
	}

	[TestMethod]
	public void LegacyProjects_AreTheOnlyExemptions()
		=> CollectionAssert.AreEquivalent(new[] { "TombLib.Scripting.UI", "TombIDE.ScriptingStudio" }, ScriptingAssemblies.Exempt);

	[DataTestMethod]
	[DataRow("TombLib.Scripting.ClassicScript")]
	[DataRow("TombLib.Scripting.GameFlowScript")]
	[DataRow("TombLib.Scripting.TRX")]
	[DataRow("TombLib.Scripting.Lua")]
	[Ignore(Phase2)]
	public void Language_TargetsNet8WithoutWindows(string language)
		=> Assert.IsFalse(ScriptingAssemblies.IsWindowsTargeted(ScriptingAssemblies.Load(language)), $"{language} must target net8.0.");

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
	[Ignore(Phase2 + " It also decides the packages the languages use today but section 2.1 does not list: NLog, NCalc, Nickelony.Toolkit.ColorSpaces.")]
	public void Language_OnlyReferencesAllowedPackages(string language)
		=> AssertOnlyAllowedReferences(language);

	[DataTestMethod]
	[DataRow("TombLib.Scripting.ClassicScript")]
	[DataRow("TombLib.Scripting.GameFlowScript")]
	[DataRow("TombLib.Scripting.TRX")]
	[DataRow("TombLib.Scripting.Lua")]
	[Ignore("Phase 2: each language implements IScriptLanguage from the core.")]
	public void Language_ReferencesTheCore(string language)
		=> Assert.IsTrue(ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(language)).Contains(ScriptingAssemblies.Core, StringComparer.Ordinal), $"{language} must reference TombLib.Scripting.");

	// Engines.

	[TestMethod]
	[Ignore("Phase 2: TombLib.Scripting.Engines is created.")]
	public void Engines_TargetNet8WithoutWindows()
		=> Assert.IsFalse(ScriptingAssemblies.IsWindowsTargeted(ScriptingAssemblies.Load(ScriptingAssemblies.Engines)), "TombLib.Scripting.Engines must target net8.0.");

	[TestMethod]
	[Ignore("Phase 2: TombLib.Scripting.Engines is created.")]
	public void Engines_DoNotReferenceUiOrHostAssemblies()
		=> AssertNoForbiddenReferences(ScriptingAssemblies.Engines);

	[TestMethod]
	[Ignore("Phase 2: TombLib.Scripting.Engines is created.")]
	public void Engines_OnlyReferenceAllowedPackages()
		=> AssertOnlyAllowedReferences(ScriptingAssemblies.Engines);

	[TestMethod]
	[Ignore("Phase 2: TombLib.Scripting.Engines is created and references every language library.")]
	public void Engines_ReferenceTheCoreAndEveryLanguage()
	{
		string[] references = ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(ScriptingAssemblies.Engines));

		Assert.IsTrue(references.Contains(ScriptingAssemblies.Core, StringComparer.Ordinal), "TombLib.Scripting.Engines must reference TombLib.Scripting.");

		foreach (string language in ScriptingAssemblies.Languages)
			Assert.IsTrue(references.Contains(language, StringComparer.Ordinal), $"TombLib.Scripting.Engines must reference {language}.");
	}

	private static void AssertNoForbiddenReferences(string assemblyName)
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(assemblyName))
			.Where(static name => ScriptingAssemblies.ForbiddenInLayerA.Contains(name, StringComparer.Ordinal))];

		Assert.AreEqual(0, offending.Length, $"{assemblyName} is Layer A and must not reference UI or host assemblies: {string.Join(", ", offending)}");
	}

	private static void AssertOnlyAllowedReferences(string assemblyName)
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(assemblyName))
			.Where(static name => !ScriptingAssemblies.IsAllowedInLayerA(name))];

		Assert.AreEqual(0, offending.Length, $"{assemblyName} references assemblies outside the Layer A list of plan section 2.1: {string.Join(", ", offending)}");
	}
}
