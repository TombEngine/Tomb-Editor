using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.GameFlowScript.Diagnostics;
using TombLib.Scripting.GameFlowScript.Services;

namespace TombLib.Scripting.Tests.GameFlow.Diagnostics;

[TestClass]
public class GameFlowDiagnosticsProviderTests
{
	// A trimmed script in the shape of the TR3 preset: every keyword of it is valid.
	private const string PresetScript =
		"//--------------------------------------\r\n"
		+ "// Sample script file\r\n"
		+ "//--------------------------------------\r\n"
		+ "\r\n"
		+ "DESCRIPTION: Sample script file\r\n"
		+ "PCGameStrings: ENGLISH.TXT\r\n"
		+ "\r\n"
		+ "OPTIONS:\r\n"
		+ "\r\n"
		+ "\tPCNOINPUT_TIME: 9000\r\n"
		+ "\tCYPHER_CODE: 166\r\n"
		+ "\tSELECT_ANY_LEVEL:\r\n"
		+ "\r\n"
		+ "END:\r\n"
		+ "\r\n"
		+ "TITLE:\r\n"
		+ "\r\n"
		+ "\tGAME: data/title.tr2\r\n"
		+ "\tPCFILE: pix/titleuk.bmp\r\n"
		+ "\tTRACK: 5\r\n"
		+ "\r\n"
		+ "END:\r\n"
		+ "\r\n"
		+ "FRONTEND:\r\n"
		+ "\r\n"
		+ "\t// Add something here...\r\n"
		+ "\r\n"
		+ "END:\r\n"
		+ "\r\n"
		+ "GYM: Training House\r\n"
		+ "\r\n"
		+ "\tLOAD_PIC: pix/house.bmp\r\n"
		+ "\tTRACK: 2\r\n"
		+ "\tKEY1: Racetrack Key\r\n"
		+ "\tGAME: data/house.tr2\r\n"
		+ "\r\n"
		+ "END:\r\n"
		+ "\r\n"
		+ "LEVEL: Caves\r\n"
		+ "\tGAME: data/caves.tr2\r\n"
		+ "END:\r\n";

	private static IReadOnlyList<Diagnostic> Analyze(string text)
		=> new GameFlowDiagnosticsProvider(new GameFlowScriptLineService()).GetDiagnostics(new DiagnosticsRequest(DocumentUri.Untitled("script"), text));

	private static string Slice(string text, Diagnostic diagnostic)
		=> text.Substring(diagnostic.Range.Offset, diagnostic.Range.Length);

	[TestMethod]
	public void PresetScript_HasNoDiagnostics()
		=> Assert.AreEqual(0, Analyze(PresetScript).Count, string.Join("; ", Analyze(PresetScript).Select(diagnostic => diagnostic.Message)));

	[TestMethod]
	public void UnknownKeyword_IsAWarningOnTheKeyword()
	{
		const string text = "OPTIONS:\r\n\tNO_SUCH_THING: 5\r\nEND:\r\n";

		Diagnostic diagnostic = Analyze(text).Single();

		Assert.AreEqual(DiagnosticSeverity.Warning, diagnostic.Severity);
		Assert.AreEqual("NO_SUCH_THING", Slice(text, diagnostic));
		StringAssert.Contains(diagnostic.Message, "Unknown keyword 'NO_SUCH_THING'");
		Assert.AreEqual("GameFlow", diagnostic.Source);
	}

	[TestMethod]
	public void KeywordsAreMatchedIgnoringCase()
		=> Assert.AreEqual(0, Analyze("options:\r\n\tcypher_code: 5\r\nEND:\r\n").Count);

	[TestMethod]
	public void KeywordInAComment_IsIgnored()
		=> Assert.AreEqual(0, Analyze("OPTIONS:\r\n\t// NO_SUCH_THING: 5\r\nEND:\r\n").Count);

	[TestMethod]
	public void EndWithoutAnOpenSection_IsAnError()
	{
		const string text = "TITLE:\r\nEND:\r\nEND:\r\n";

		Diagnostic diagnostic = Analyze(text).Single();

		Assert.AreEqual(DiagnosticSeverity.Error, diagnostic.Severity);
		Assert.AreEqual("END", Slice(text, diagnostic));
		StringAssert.Contains(diagnostic.Message, "no open section");
	}

	[TestMethod]
	public void SectionOpenAtTheEndOfTheFile_IsAnErrorOnItsHeader()
	{
		const string text = "TITLE:\r\nEND:\r\nLEVEL: Caves\r\n\tGAME: data/c.tr2\r\n";

		Diagnostic diagnostic = Analyze(text).Single();

		Assert.AreEqual(DiagnosticSeverity.Error, diagnostic.Severity);
		Assert.AreEqual("LEVEL", Slice(text, diagnostic));
		StringAssert.Contains(diagnostic.Message, "Section LEVEL is not closed");
	}

	[TestMethod]
	public void SectionThatStartsInsideAnOpenSection_IsAnErrorAtTheNewHeader()
	{
		const string text = "TITLE:\r\n\tTRACK: 5\r\nLEVEL: Caves\r\nEND:\r\n";

		Diagnostic diagnostic = Analyze(text).Single();

		Assert.AreEqual(DiagnosticSeverity.Error, diagnostic.Severity);
		Assert.AreEqual("LEVEL", Slice(text, diagnostic));
		StringAssert.Contains(diagnostic.Message, "section TITLE (line 1)");
	}

	[TestMethod]
	public void LevelWithoutAName_IsAnError()
	{
		const string text = "LEVEL:\r\n\tGAME: data/c.tr2\r\nEND:\r\n";

		Diagnostic diagnostic = Analyze(text).Single();

		Assert.AreEqual(DiagnosticSeverity.Error, diagnostic.Severity);
		StringAssert.Contains(diagnostic.Message, "needs a name");
	}

	[TestMethod]
	public void LevelWithTheNameOfAnEarlierLevel_IsAWarningOnTheName()
	{
		const string text = "LEVEL: Caves\r\nEND:\r\nLEVEL:   caves  // again\r\nEND:\r\n";

		Diagnostic diagnostic = Analyze(text).Single();

		Assert.AreEqual(DiagnosticSeverity.Warning, diagnostic.Severity);
		Assert.AreEqual("caves", Slice(text, diagnostic));
		StringAssert.Contains(diagnostic.Message, "already used in line 1");
	}

	[TestMethod]
	public void StringSectionsAreNotBlocks()
		=> Assert.AreEqual(0, Analyze("GAME_STRINGS:\r\n\tFirst\r\nPC_STRINGS:\r\n\tSecond\r\n").Count);

	[TestMethod]
	public void LinesWithoutAKeywordAndAColon_AreIgnored()
		=> Assert.AreEqual(0, Analyze("OPTIONS:\r\n\tjust some text without a colon\r\n\t  \r\nEND:\r\n").Count);

	[TestMethod]
	public void EmptyDocument_HasNoDiagnostics()
		=> Assert.AreEqual(0, Analyze(string.Empty).Count);

	[TestMethod]
	public async Task GetDiagnosticsAsync_ReturnsTheSameResult()
	{
		var provider = new GameFlowDiagnosticsProvider(new GameFlowScriptLineService());
		var request = new DiagnosticsRequest(DocumentUri.Untitled("script"), "OPTIONS:\r\n\tNO_SUCH_THING: 5\r\nEND:\r\n");

		IReadOnlyList<Diagnostic> asynchronous = await provider.GetDiagnosticsAsync(request);

		CollectionAssert.AreEqual(provider.GetDiagnostics(request).ToList(), asynchronous.ToList());
	}
}
