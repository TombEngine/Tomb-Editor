using System.Reflection;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Checks the allowance tables and the metadata loading that the architecture rules stand on, so a rule cannot pass because
/// its helper was too generous or loaded nothing.
/// </summary>
[TestClass]
public class ScriptingAssembliesTests
{
	private const string ClassicScript = "TombLib.Scripting.ClassicScript";
	private const string Lua = "TombLib.Scripting.Lua";
	private const string Trx = "TombLib.Scripting.TRX";

	[DataTestMethod]
	[DataRow("NCalc")]
	[DataRow("CoreCLR-NCalc")]
	[DataRow("TRNGScriptCompiler")]
	[DataRow("TRNGScriptCompiler.Core")]
	[DataRow("TRNGScriptCompiler.LanguageService")]
	public void ClassicScriptOnlyReferences_AreAllowedForClassicScriptAndNoOtherProject(string reference)
	{
		Assert.IsTrue(ScriptingAssemblies.IsAllowedInLayerA(ClassicScript, reference));

		foreach (string other in new[] { ScriptingAssemblies.Core, ScriptingAssemblies.Engines, Lua, Trx, "TombLib.Scripting.GameFlowScript" })
			Assert.IsFalse(ScriptingAssemblies.IsAllowedInLayerA(other, reference), $"{reference} is allowed for ClassicScript only, not for {other}.");
	}

	[DataTestMethod]
	[DataRow("Nickelony.Lsp.Lua")]
	[DataRow("Nickelony.Lsp.Provider")]
	[DataRow("Nickelony.Lsp.Client")]
	public void LuaOnlyReferences_AreAllowedForLuaAndNoOtherProject(string reference)
	{
		Assert.IsTrue(ScriptingAssemblies.IsAllowedInLayerA(Lua, reference));
		Assert.IsFalse(ScriptingAssemblies.IsAllowedInLayerA(ClassicScript, reference));
		Assert.IsFalse(ScriptingAssemblies.IsAllowedInLayerA(ScriptingAssemblies.Core, reference));
	}

	[TestMethod]
	public void ScriptingProjectReferences_FollowTheDirectionCoreLanguageEngines()
	{
		Assert.AreEqual(0, ScriptingAssemblies.GetAllowedScriptingProjects(ScriptingAssemblies.Core).Length);
		CollectionAssert.AreEqual(new[] { ScriptingAssemblies.Core }, ScriptingAssemblies.GetAllowedScriptingProjects(Lua));
		Assert.IsFalse(ScriptingAssemblies.IsAllowedInLayerA(Lua, Trx));
		Assert.IsFalse(ScriptingAssemblies.IsAllowedInLayerA(Lua, ScriptingAssemblies.Engines));
		Assert.IsTrue(ScriptingAssemblies.IsAllowedInLayerA(ScriptingAssemblies.Engines, Trx));
		Assert.IsTrue(ScriptingAssemblies.IsAllowedInLayerA(ScriptingAssemblies.Engines, ScriptingAssemblies.Core));
		Assert.IsFalse(ScriptingAssemblies.IsAllowedInLayerA(ScriptingAssemblies.Core, Lua));
	}

	[TestMethod]
	public void NoAllowedReferenceIsAUiOrHostAssembly()
	{
		string[] overlap = [.. ScriptingAssemblies.AllowedInLayerA.Intersect(ScriptingAssemblies.ForbiddenInLayerA, StringComparer.Ordinal)];

		Assert.AreEqual(0, overlap.Length, string.Join(", ", overlap));
	}

	[TestMethod]
	public void LegacyUi_LoadsAsMetadataWithItsWpfReferences()
	{
		Assembly ui = LegacyAssemblies.LoadUi();

		Assert.AreEqual(ScriptingAssemblies.LegacyUi, ui.GetName().Name);
		Assert.IsTrue(ui.GetExportedTypes().Length > 0, "The legacy UI project exports no type; the surface rules would pass on nothing.");
		CollectionAssert.Contains(ScriptingAssemblies.GetReferencedNames(ui), "PresentationFramework");
		Assert.IsTrue(ScriptingAssemblies.IsWindowsTargeted(ui));
	}
}
