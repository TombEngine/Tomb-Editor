namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Checks the source rules themselves, so the studio architecture tests can be trusted.
/// </summary>
[TestClass]
public class SourceScannerTests
{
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
