using Nickelony.CodeKit.Editor.AutoClosing;
using Nickelony.CodeKit.Editor.Comments;
using Nickelony.CodeKit.Editor.Indentation;
using Nickelony.CodeKit.Editor.Languages;
using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;
using TombLib.Scripting.TRX;

namespace TombLib.Scripting.Tests.Languages;

/// <summary>
/// The <c>language-configuration.json</c> that each language ships: the editor behaviors that come from it (comments,
/// auto-closing pairs, indentation) are what the user types against, so the files are read from the build output exactly as the
/// editor host reads them.
/// </summary>
[TestClass]
public class BundledLanguageConfigurationTests
{
	private static readonly IScriptResourceLocator s_resources = new ScriptResourceLocator(AppContext.BaseDirectory);

	private static LanguageConfiguration Load(IScriptLanguage language)
	{
		ScriptLanguageConfigurationResult result = ScriptLanguageConfigurationReader.Read(language.Assets, s_resources);

		Assert.IsTrue(result.IsLoaded, $"{language.DisplayName}: {result.Issue}");

		return result.Configuration;
	}

	private static string ToggleLineComment(LanguageConfiguration configuration, string text, TextRange selection)
	{
		var request = new LineCommentRequest(
			new StringTextSnapshot(text),
			selection,
			configuration.Comments,
			LineCommentActionKind.Toggle,
			LineCommentSpacingStyle.SpaceAfterDelimiter);

		Assert.IsTrue(LineCommentPlanner.TryPlan(request, out LineCommentEdit edit));

		return text.Remove(edit.ReplaceRange.Offset, edit.ReplaceRange.Length).Insert(edit.ReplaceRange.Offset, edit.NewText);
	}

	private static EnterActionKind Enter(LanguageConfiguration configuration, string previousLine, string currentLine)
		=> configuration.CreateIndentationPolicy()
			.GetEnterAction(new IndentationRequest(previousLine, currentLine, "\t"))
			.Kind;

	public static IEnumerable<object[]> Languages =>
	[
		[new IrisScriptLanguage()],
		[new GameFlowLanguage()],
		[new TrxLanguage()],
		[new LuaLanguage()]
	];

	[DataTestMethod]
	[DynamicData(nameof(Languages))]
	public void EveryLanguage_ShipsAConfigurationThatTheEditorHostCanRead(IScriptLanguage language)
	{
		LanguageConfiguration configuration = Load(language);

		Assert.IsNotNull(configuration.Comments.LineCommentDelimiter, $"{language.DisplayName} has a line comment, so the comment command works.");
		Assert.IsTrue(configuration.Brackets.Count > 0, $"{language.DisplayName} has brackets, so the matching-bracket command works.");
	}

	[DataTestMethod]
	[DataRow("irisScript", ";")]
	[DataRow("gameFlow", "//")]
	[DataRow("trx", "//")]
	[DataRow("lua", "--")]
	public void LineCommentDelimiter_IsTheOneOfTheOldEditor(string id, string delimiter)
	{
		IScriptLanguage language = Languages.Select(static entry => (IScriptLanguage)entry[0]).Single(candidate => candidate.Id.Value == id);

		Assert.AreEqual(delimiter, Load(language).Comments.LineCommentDelimiter);
	}

	[TestMethod]
	public void IrisScript_TogglesTheLineCommentWithSemicolonsAndBracketsASectionName()
	{
		LanguageConfiguration configuration = Load(new IrisScriptLanguage());

		Assert.AreEqual("; [Level]\n; Name=Home", ToggleLineComment(configuration, "[Level]\nName=Home", new TextRange(0, 17)));
		Assert.IsTrue(configuration.Brackets.Any(static pair => pair.Open == '[' && pair.Close == ']'));
	}

	[TestMethod]
	public void IrisScript_ClosesASquareBracketAndAQuoteThatIsNotInAComment()
	{
		LanguageConfiguration configuration = Load(new IrisScriptLanguage());

		Assert.IsTrue(configuration.AutoClosingPairs.Any(static pair => pair.Open == "[" && pair.Close == "]"));
		Assert.IsTrue(configuration.AutoClosingPairs.Any(static pair => pair.Open == "\"" && pair.Close == "\"" && pair.NotIn.HasFlag(AutoClosingScopeKinds.Comment)));
	}

	[TestMethod]
	public void Lua_TogglesLineCommentsAndKeepsTheBlockCommentDelimiters()
	{
		LanguageConfiguration configuration = Load(new LuaLanguage());

		Assert.AreEqual("-- local x = 1", ToggleLineComment(configuration, "local x = 1", new TextRange(0, 0)));
		Assert.AreEqual("--[[", configuration.Comments.BlockComment?.Open);
		Assert.AreEqual("]]", configuration.Comments.BlockComment?.Close);
	}

	[TestMethod]
	public void Lua_ClosesTheBracketsAndTheDoubleQuoteOutsideStringsAndComments()
	{
		LanguageConfiguration configuration = Load(new LuaLanguage());
		string[] opens = [.. configuration.AutoClosingPairs.Select(static pair => pair.Open)];

		// The old Lua editor closed ( { [ and " and nothing else.
		CollectionAssert.AreEquivalent(new[] { "(", "[", "{", "\"" }, opens);

		foreach (AutoClosingPair quote in configuration.AutoClosingPairs.Where(static pair => pair.Open is "\""))
			Assert.IsTrue(quote.NotIn.HasFlag(AutoClosingScopeKinds.StringLiteral | AutoClosingScopeKinds.Comment), $"{quote.Open} must not close inside a string or comment.");
	}

	[DataTestMethod]
	[DynamicData(nameof(Languages))]
	public void EveryLanguage_ClosesOnlyThePairsOfTheOldEditors_NeverTheSingleQuote(IScriptLanguage language)
	{
		// TextEditorBase.HandleAutoClosing of the old studio closed ( { [ and the double quote in every language, and never the single
		// quote; each language keeps the subset its old editor had (the per-language tests).
		string[] opens = [.. Load(language).AutoClosingPairs.Select(static pair => pair.Open)];

		CollectionAssert.IsSubsetOf(opens, new[] { "(", "[", "{", "\"" }, language.DisplayName);
	}

	[DataTestMethod]
	[DataRow("function foo()", "", EnterActionKind.Indent)]
	[DataRow("local function foo(a, b)", "", EnterActionKind.Indent)]
	[DataRow("local function foo() return 1 end", "", EnterActionKind.None)]
	[DataRow("if x then", "", EnterActionKind.Indent)]
	[DataRow("if x then -- why", "", EnterActionKind.Indent)]
	[DataRow("if x then return end", "", EnterActionKind.None)]
	[DataRow("elseif y then", "", EnterActionKind.Indent)]
	[DataRow("else", "", EnterActionKind.Indent)]
	[DataRow("for i = 1, 10 do", "", EnterActionKind.Indent)]
	[DataRow("while running do", "", EnterActionKind.Indent)]
	[DataRow("repeat", "", EnterActionKind.Indent)]
	[DataRow("local t = {", "", EnterActionKind.Indent)]
	[DataRow("call(", "", EnterActionKind.Indent)]
	[DataRow("handler = function()", "", EnterActionKind.Indent)]
	[DataRow("x = 1", "", EnterActionKind.None)]
	[DataRow("-- if x then", "", EnterActionKind.None)]
	[DataRow("x = 1", "end", EnterActionKind.Outdent)]
	[DataRow("x = 1", "else", EnterActionKind.Outdent)]
	[DataRow("x = 1", "elseif y then", EnterActionKind.Outdent)]
	[DataRow("x = 1", "until done", EnterActionKind.Outdent)]
	[DataRow("x = 1", "}", EnterActionKind.Outdent)]
	[DataRow("if x then", "end", EnterActionKind.IndentOutdent)]
	[DataRow("local t = {", "}", EnterActionKind.IndentOutdent)]
	public void Lua_IndentsAfterABlockOpensAndOutdentsWhereItCloses(string previousLine, string currentLine, EnterActionKind expected)
		=> Assert.AreEqual(expected, Enter(Load(new LuaLanguage()), previousLine, currentLine), $"'{previousLine}' then '{currentLine}'");

	[TestMethod]
	public void Lua_WordPatternTakesAnIdentifierOrANumberAsOneWord()
	{
		LanguageConfiguration configuration = Load(new LuaLanguage());

		Assert.IsNotNull(configuration.WordPattern);
		Assert.AreEqual("player_hp", configuration.WordPattern.Match("player_hp = 3").Value);
	}

	[TestMethod]
	public void GameFlow_ClosesNothingAsTheOldEditorDoesAndTogglesSlashComments()
	{
		LanguageConfiguration configuration = Load(new GameFlowLanguage());

		// The old GameFlow editor had every auto-closing option off by default (parity inventory, section 5).
		Assert.AreEqual(0, configuration.AutoClosingPairs.Count);
		Assert.AreEqual("// \"Name\": 1", ToggleLineComment(configuration, "\"Name\": 1", new TextRange(0, 0)));
		Assert.IsTrue(configuration.Comments.StringLiteralStyles.HasFlag(StringLiteralStyles.TripleDoubleQuoted));
	}

	[TestMethod]
	public void Trx_ClosesBracesBracketsAndTheDoubleQuoteButNotParenthesesAsTheOldEditorDoes()
	{
		LanguageConfiguration configuration = Load(new TrxLanguage());
		string[] opens = [.. configuration.AutoClosingPairs.Select(static pair => pair.Open)];

		CollectionAssert.AreEquivalent(new[] { "{", "[", "\"" }, opens);
	}

	// Parity recheck P4: Enter between { } or [ ] puts the closer on its own line with an indented line between, as the old editor did.
	[DataTestMethod]
	[DataRow("\"levels\": {", "}", EnterActionKind.IndentOutdent)]
	[DataRow("\"levels\": [", "]", EnterActionKind.IndentOutdent)]
	[DataRow("\"levels\": [ // all", "]", EnterActionKind.IndentOutdent)]
	[DataRow("{", "", EnterActionKind.Indent)]
	[DataRow("\"title\": \"x\",", "", EnterActionKind.None)]
	[DataRow("\"title\": \"x\"", "}", EnterActionKind.Outdent)]
	public void Trx_EnterBetweenBracketsOpensAnIndentedLine_AndOutdentsTheCloser(string previousLine, string currentLine, EnterActionKind expected)
		=> Assert.AreEqual(expected, Enter(Load(new TrxLanguage()), previousLine, currentLine), $"'{previousLine}' then '{currentLine}'");

	[TestMethod]
	public void Trx_HasLineAndBlockCommentsAndTreatsBothQuotesAsStrings()
	{
		LanguageConfiguration configuration = Load(new TrxLanguage());

		Assert.AreEqual("/*", configuration.Comments.BlockComment?.Open);
		Assert.AreEqual("*/", configuration.Comments.BlockComment?.Close);
		Assert.IsTrue(configuration.Comments.StringLiteralStyles.HasFlag(StringLiteralStyles.DoubleQuoted));
		Assert.IsTrue(configuration.Comments.StringLiteralStyles.HasFlag(StringLiteralStyles.SingleQuoted));
	}
}
