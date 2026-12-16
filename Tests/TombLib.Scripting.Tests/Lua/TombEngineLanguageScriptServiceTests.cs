using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.Lua.Documents;
using TombLib.Scripting.Tests.Editing;

namespace TombLib.Scripting.Tests;

[TestClass]
public class TombEngineLanguageScriptServiceTests
{
	private const string Entry = "    newLevel = { \"New Level\" }";

	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\Script\Strings.lua");

	private readonly TombEngineLanguageScriptService _service = new();

	private static string Join(params string[] lines)
		=> string.Join(Environment.NewLine, lines);

	private (LanguageScriptInsertion? Insertion, string Text) Insert(string text)
	{
		LanguageScriptInsertion? insertion = _service.InsertLanguageScript(s_uri, new StringTextSnapshot(text), Entry);

		return (insertion, WorkspaceEditText.Apply(text, insertion?.Edit));
	}

	[TestMethod]
	public void InsertLanguageScript_InsertsAfterExistingEntry()
	{
		(LanguageScriptInsertion? insertion, string text) = Insert(Join(
			"local strings = {",
			"    existing = { \"Existing\" }",
			"}",
			string.Empty,
			"TEN.Flow.SetStrings(strings)"));

		Assert.AreEqual(3, insertion?.LineNumber);
		StringAssert.Contains(text, "existing = { \"Existing\" },");
		StringAssert.Contains(text, "newLevel = { \"New Level\" }");
		Assert.AreEqual(Entry, text.Split(Environment.NewLine)[2]);
	}

	[TestMethod]
	public void InsertLanguageScript_InsertsIntoEmptyTable()
	{
		(LanguageScriptInsertion? insertion, string text) = Insert(Join(
			"local strings = {",
			"}",
			string.Empty,
			"TEN.Flow.SetStrings(strings)"));

		Assert.AreEqual(2, insertion?.LineNumber);
		StringAssert.Contains(text, "local strings = {" + Environment.NewLine + Entry + Environment.NewLine + "}");
	}

	[TestMethod]
	public void InsertLanguageScript_IgnoresQuotedBracesAndCommentMarkers()
	{
		(LanguageScriptInsertion? insertion, string text) = Insert(Join(
			"local strings = {",
			"    existing = { \"A } brace and -- comment marker\" }",
			"}",
			string.Empty,
			"TEN.Flow.SetStrings(strings)"));

		Assert.AreEqual(3, insertion?.LineNumber);
		StringAssert.Contains(text, "existing = { \"A } brace and -- comment marker\" },");
		StringAssert.Contains(text, "newLevel = { \"New Level\" }");
	}

	[TestMethod]
	public void InsertLanguageScript_PlacesCommaBeforeTrailingComment()
	{
		(LanguageScriptInsertion? insertion, string text) = Insert(Join(
			"local strings = {",
			"    existing = { \"Existing\" } -- note",
			"}",
			string.Empty,
			"TEN.Flow.SetStrings(strings)"));

		Assert.AreEqual(3, insertion?.LineNumber);
		StringAssert.Contains(text, "existing = { \"Existing\" }, -- note");
		StringAssert.Contains(text, "newLevel = { \"New Level\" }");
	}

	[TestMethod]
	public void InsertLanguageScript_IgnoresEscapedQuotesAndCommentMarkersInsideStrings()
	{
		(LanguageScriptInsertion? insertion, string text) = Insert(Join(
			"local strings = {",
			"    existing = { \"A \\\"quoted\\\" } brace and -- marker\" } -- note",
			"}",
			string.Empty,
			"TEN.Flow.SetStrings(strings)"));

		Assert.AreEqual(3, insertion?.LineNumber);
		StringAssert.Contains(text, "existing = { \"A \\\"quoted\\\" } brace and -- marker\" }, -- note");
		StringAssert.Contains(text, "newLevel = { \"New Level\" }");
	}

	[TestMethod]
	public void InsertLanguageScript_IgnoresBracesInsideLongStrings()
	{
		(LanguageScriptInsertion? insertion, string text) = Insert(Join(
			"local strings = {",
			"    existing = { [[A } brace inside a long string]] }",
			"}",
			string.Empty,
			"TEN.Flow.SetStrings(strings)"));

		Assert.AreEqual(3, insertion?.LineNumber);
		StringAssert.Contains(text, "existing = { [[A } brace inside a long string]] },");
		StringAssert.Contains(text, "newLevel = { \"New Level\" }");
	}

	[TestMethod]
	public void InsertLanguageScript_ReturnsNullWhenStringsTableIsMissing()
	{
		string original = Join(
			"local other = {}",
			string.Empty,
			"TEN.Flow.SetStrings(strings)");

		(LanguageScriptInsertion? insertion, string text) = Insert(original);

		Assert.IsNull(insertion);
		Assert.AreEqual(original, text);
	}

	[TestMethod]
	public void InsertLanguageScript_LastEntryWithoutTrailingTextTakesOneCombinedInsert()
	{
		const string original = "local strings = {\r\n    existing = { \"Existing\" }\r\n}\r\nTEN.Flow.SetStrings(strings)";

		LanguageScriptInsertion? insertion = _service.InsertLanguageScript(s_uri, new StringTextSnapshot(original), Entry);

		Assert.IsNotNull(insertion);
		Assert.AreEqual(1, insertion.Edit.DocumentEdits[0].TextEdits.Count);
		Assert.AreEqual(
			"local strings = {\r\n    existing = { \"Existing\" }," + Environment.NewLine + Entry + "\r\n}\r\nTEN.Flow.SetStrings(strings)",
			WorkspaceEditText.Apply(original, insertion.Edit));
	}

	[TestMethod]
	public void InsertLanguageScript_EntryAlreadyEndingInACommaGetsNoSecondComma()
	{
		(_, string text) = Insert(Join(
			"local strings = {",
			"    existing = { \"Existing\" },",
			"}",
			"TEN.Flow.SetStrings(strings)"));

		StringAssert.Contains(text, "existing = { \"Existing\" }," + Environment.NewLine + Entry);
		Assert.IsFalse(text.Contains(",,"));
	}
}
