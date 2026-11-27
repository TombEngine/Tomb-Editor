namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Checks the source rules themselves, so the studio architecture tests can be trusted.
/// </summary>
[TestClass]
public class SourceScannerTests
{
	[TestMethod]
	[DataRow("using TombIDE.Shared;")]
	[DataRow("using TombIDE.Shared.Classes;")]
	[DataRow("global using TombIDE.Shared.SharedClasses;")]
	[DataRow("using static TombIDE.Shared.NewStructure.PathHelper;")]
	[DataRow("using Helper = TombIDE.Shared.GameVersionHelper;")]
	[DataRow("class A { void M() { var p = TombIDE.Shared.NewStructure.PathHelper.Get(); } }")]
	[DataRow("class A { TombIDE.Shared.SharedClasses.IDE Ide; }")]
	public void UsesTombIdeShared_RealUse_IsFound(string source)
		=> Assert.IsTrue(SourceScanner.UsesTombIdeShared(source));

	[TestMethod]
	[DataRow("// using TombIDE.Shared;")]
	[DataRow("/* TombIDE.Shared.IDE */ class A { }")]
	[DataRow("/// <see cref=\"TombIDE.Shared.IDE\"/>\nclass A { }")]
	[DataRow("class A { string s = \"TombIDE.Shared\"; }")]
	[DataRow("namespace TombIDE.ScriptingStudio.Next; class A { }")]
	[DataRow("using Other.TombIDE.Shared;")]
	[DataRow("class SharedTombIDE { }")]
	public void UsesTombIdeShared_CommentLiteralOrOtherName_IsNotAFinding(string source)
		=> Assert.IsFalse(SourceScanner.UsesTombIdeShared(source));

	[TestMethod]
	[DataRow("class A { void M() { var p = PathHelper.GetScriptFilePath(\"x\"); } }")]
	[DataRow("class A { GameVersionHelper Helper; }")]
	[DataRow("using static TombIDE.Shared.SharedClasses.SharedMethods;")]
	[DataRow("class A { object L = DefaultLayouts.Classic; }")]
	[DataRow("class A { void M() { var p = IDE.Instance.Project; } }")]
	[DataRow("class A { void M() { var p = TombIDE.Shared.IDE.Instance; } }")]
	public void UsesLegacyHelpers_RealUse_IsFound(string source)
		=> Assert.IsTrue(SourceScanner.UsesLegacyHelpers(source));

	[TestMethod]
	[DataRow("// PathHelper and IDE.Instance are legacy\nclass A { }")]
	[DataRow("class A { string s = \"IDE.Instance\"; }")]
	[DataRow("class A { void M(IScriptingStudioHost host) { } }")]
	[DataRow("class A { int PathHelperCount; }")]
	[DataRow("class A { object IDEInstance; }")]
	[DataRow("class A { void M(IDE ide) { var p = ide.Instance; } }")]
	public void UsesLegacyHelpers_CommentLiteralOrOtherName_IsNotAFinding(string source)
		=> Assert.IsFalse(SourceScanner.UsesLegacyHelpers(source));

	[TestMethod]
	[DataRow("class A { TRVersion.Game game; }")]
	[DataRow("class A { IGameProject Project { get; } }")]
	[DataRow("class A { void M(ILevelProject level) { } }")]
	[DataRow("class A { string s = \"Level.trproj\"; }")]
	[DataRow("class A { string s = \"*.TRLVL\"; }")]
	[DataRow("class A { void M() { var f = new TrprojFile(); } }")]
	public void UsesProjectModel_RealUse_IsFound(string source)
		=> Assert.IsTrue(SourceScanner.UsesProjectModel(source));

	[TestMethod]
	[DataRow("// IGameProject is read by the factory only\nclass A { }")]
	[DataRow("/// <summary>The TRVersion of the project.</summary>\nclass A { }")]
	[DataRow("class A { string s = \"trproject\"; }")]
	[DataRow("class A { int TRVersionCount; }")]
	public void UsesProjectModel_CommentOrOtherName_IsNotAFinding(string source)
		=> Assert.IsFalse(SourceScanner.UsesProjectModel(source));

	[TestMethod]
	public void Studio_AdapterFilesAreFoundByTheRules_SoTheyAreNotVacuous()
	{
		// The old TombIDE adapter over the game project is the file that reads the project model (IGameProject, TRVersion) on the host side of the contract: the scanner must say so, or the
		// rule that the studio reads none would pass for any file. The studio itself has no such file since the contract carries an engine id and a profile id (plan step 8.1).
		string adapter = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombIDE", "TombIDE", "Hosting", "GameProjectScriptingSource.cs");

		Assert.IsTrue(File.Exists(adapter), "The adapter over the game project is missing: " + adapter);
		Assert.IsTrue(SourceScanner.UsesProjectModel(File.ReadAllText(adapter)), "The scanner finds no project model in the adapter over the game project.");
	}

	[TestMethod]
	[DataRow("class TenApiService { }", false)]
	[DataRow("class TENApiService { }", true)]
	[DataRow("class A { string s = \".API\"; }", true)]
	[DataRow("class A { string s = \"TombEngine\"; }", true)]
	[DataRow("class A { string s = \"TRX1\"; }", true)]
	[DataRow("class A { string s = $\"{x}/TEN/Scripts\"; }", true)]
	[DataRow("class A { string s = \"Scripts\"; }", false)]
	[DataRow("// TEN API stubs live in .API\nclass A { }", false)]
	[DataRow("class A { int Tenant; string Attention; }", false)]
	public void UsesEngineConstants_FindsTokensNotComments(string source, bool expected)
		=> Assert.AreEqual(expected, SourceScanner.UsesEngineConstants(source));
}
