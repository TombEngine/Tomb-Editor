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
