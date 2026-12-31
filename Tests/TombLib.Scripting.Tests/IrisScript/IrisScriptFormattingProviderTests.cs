using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.IrisScript.Cleaning;
using TombLib.Scripting.Tests.Editing;

namespace TombLib.Scripting.Tests.IrisScript;

[TestClass]
public class IrisScriptFormattingProviderTests
{
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\Script\Script.txt");

	private const string Sample =
		"; sample script\r\n"
		+ "[Level]\r\n"
		+ "Name=Caves   \r\n"
		+ "Level =  data/caves,1\r\n"
		+ "\tLoadCamera= 0 ,0,0,   0,0,0,0\t\r\n"
		+ "\r\n"
		+ "Legend=  CUST_BAR,foo ; keep the comment\r\n";

	private const string Golden =
		"; sample script\r\n"
		+ "[Level]\r\n"
		+ "Name= Caves\r\n"
		+ "Level= data/caves, 1\r\n"
		+ "\tLoadCamera= 0, 0, 0, 0, 0, 0, 0\r\n"
		+ "\r\n"
		+ "Legend= CUST_BAR, foo ; keep the comment\r\n";

	private static IrisScriptFormattingProvider CreateProvider()
		=> new(new IrisScriptDocumentFormatter { SpaceBeforeEquals = false, SpaceAfterEquals = true, SpaceBeforeComma = false, SpaceAfterComma = true, CollapseMultipleSpaces = true });

	private static async Task<string> FormatAsync(IrisScriptFormattingProvider provider, string text)
		=> WorkspaceEditText.Apply(text, await provider.GetFormattingEditsAsync(new FormattingRequest(s_uri, text, FormattingOptions.Default)));

	[TestMethod]
	public async Task GetFormattingEditsAsync_SampleScript_MatchesTheGoldenText()
		=> Assert.AreEqual(Golden, await FormatAsync(CreateProvider(), Sample));

	[TestMethod]
	public async Task TheSpacing_IsReadFromTheOptionsEachTimeScriptIsFormatted_SoAChangeOfASettingNeedsNoNewFormatter()
	{
		var options = new IrisScriptFormatOptions();
		var provider = new IrisScriptFormattingProvider(new IrisScriptDocumentFormatter(() => options));

		Assert.AreEqual("Legend= A, B\r\n", await FormatAsync(provider, "Legend=A,B\r\n"));

		options = new IrisScriptFormatOptions(SpaceBeforeEquals: true, SpaceAfterEquals: false, SpaceBeforeComma: true, SpaceAfterComma: false);

		Assert.AreEqual("Legend =A ,B\r\n", await FormatAsync(provider, "Legend= A, B\r\n"));
	}

	[TestMethod]
	public async Task GetFormattingEditsAsync_FormattedText_HasNoEdits()
		=> Assert.AreEqual(0, (await CreateProvider().GetFormattingEditsAsync(new FormattingRequest(s_uri, Golden, FormattingOptions.Default)))!.Count);

	[TestMethod]
	public async Task GetFormattingEditsAsync_OnlyChangedLinesGetAnEdit()
	{
		IReadOnlyList<TextEdit>? edits = await CreateProvider().GetFormattingEditsAsync(new FormattingRequest(s_uri, Sample, FormattingOptions.Default));

		Assert.IsNotNull(edits);
		CollectionAssert.AreEqual(new[] { 2, 3, 4, 6 }, edits.Select(textEdit => textEdit.Range.Start.Line).ToArray());
	}

	[TestMethod]
	public async Task GetFormattingEditsAsync_KeepsTheLineTerminatorsOfTheDocument()
	{
		string result = await FormatAsync(CreateProvider(), "Name=A  \nLevel =1\n");

		Assert.AreEqual("Name= A\nLevel= 1\n", result);
	}

	[TestMethod]
	public async Task GetFormattingEditsAsync_UsesTheSpacingRulesOfItsFormatter()
	{
		var provider = new IrisScriptFormattingProvider(new IrisScriptDocumentFormatter { SpaceBeforeEquals = true, SpaceAfterEquals = true, SpaceBeforeComma = true, SpaceAfterComma = false, CollapseMultipleSpaces = true });

		Assert.AreEqual("Level = data ,1", await FormatAsync(provider, "Level=data, 1"));
	}

	[TestMethod]
	public async Task GetFormattingEditsAsync_LeavesEveryCommentAsWritten_AndGivesNoEditToACommentLine()
	{
		const string text = "; a=b,c  d  \r\n"
			+ "Name=A,B   ;  keep  =  ,  \r\n"
			+ ";[Level]\r\n"
			+ ";Name=  x,y   z\r\n"
			+ "  ; Legend =1\r\n"
			+ "Legend=1\r\n";

		IReadOnlyList<TextEdit>? edits = await CreateProvider().GetFormattingEditsAsync(new FormattingRequest(s_uri, text, FormattingOptions.Default));

		Assert.IsNotNull(edits);
		CollectionAssert.AreEqual(new[] { 1, 5 }, edits.Select(textEdit => textEdit.Range.Start.Line).ToArray(), "Only the two code lines change.");

		string result = WorkspaceEditText.Apply(text, edits);

		Assert.AreEqual(
			"; a=b,c  d  \r\nName= A, B   ;  keep  =  ,  \r\n;[Level]\r\n;Name=  x,y   z\r\n  ; Legend =1\r\nLegend= 1\r\n",
			result);
	}

	[TestMethod]
	public async Task GetFormattingEditsAsync_EmptyDocument_HasNoEdits()
		=> Assert.AreEqual(0, (await CreateProvider().GetFormattingEditsAsync(new FormattingRequest(s_uri, string.Empty, FormattingOptions.Default)))!.Count);

	[TestMethod]
	public void FormatSingleLine_MatchesFormatDocumentForOneLine()
	{
		var formatter = new IrisScriptDocumentFormatter();
		const string line = "Customize =  CUST_BAR,foo   ";

		Assert.AreEqual(formatter.FormatDocument(line), formatter.FormatSingleLine(line));
	}
}
