using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.Editor.Languages;
using Nickelony.CodeKit.Editor.LineEditing;
using System.Windows;
using System.Windows.Input;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editing;

namespace TombLib.Scripting.Wpf.Tests;

[TestClass]
public class ScriptEditingBehaviorsTests
{
	private const string SemicolonLanguage = """
		{
		  "comments": { "lineComment": ";" },
		  "brackets": [["[", "]"]],
		  "autoClosingPairs": [{ "open": "[", "close": "]" }, { "open": "\"", "close": "\"", "notIn": ["comment"] }]
		}
		""";

	private const string HashLanguage = """
		{
		  "comments": { "lineComment": "#" },
		  "autoClosingPairs": [{ "open": "(", "close": ")" }]
		}
		""";

	private static LanguageConfiguration Parse(string json)
		=> LanguageConfigurationParser.Parse(json);

	private static LanguageConfiguration ReadLua()
	{
		ScriptLanguageConfigurationResult result = ScriptLanguageConfigurationReader.Read(new LuaLanguage().Assets, new ScriptResourceLocator(AppContext.BaseDirectory));

		Assert.IsTrue(result.IsLoaded, result.Issue);

		return result.Configuration;
	}

	private static TextEditor CreateEditor(string text = "", int caret = 0)
		=> new() { Text = text, CaretOffset = caret };

	private static void Type(TextEditor editor, string text)
		=> editor.TextArea.PerformTextInput(text);

	[TestMethod]
	public void TypingAnOpeningBracket_ClosesItAndLeavesTheCaretBetween() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		Type(editor, "[");

		Assert.AreEqual("[]", editor.Text);
		Assert.AreEqual(1, editor.CaretOffset);
	});

	[TestMethod]
	public void TypingTheClosingBracketOfAnAutoClosedPair_StepsOverIt() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		Type(editor, "[");
		Type(editor, "]");

		Assert.AreEqual("[]", editor.Text);
		Assert.AreEqual(2, editor.CaretOffset);
	});

	[TestMethod]
	public void TypingAQuoteInAComment_ClosesNothing() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("; it", caret: 4);
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		Type(editor, "\"");

		Assert.AreEqual("; it\"", editor.Text);
	});

	[TestMethod]
	public void TypingAQuoteOutsideAComment_ClosesIt() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		Type(editor, "\"");

		Assert.AreEqual("\"\"", editor.Text);
	});

	[TestMethod]
	public void ALanguageWithoutPairs_ClosesNothing() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, LanguageConfiguration.Default);

		Type(editor, "(");

		Assert.AreEqual("(", editor.Text);
	});

	[TestMethod]
	public void ToggleLineComment_CommentsEverySelectedLineAndRemovesTheCommentAgain() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("a\nb\nc");
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		editor.SelectAll();
		behaviors.ToggleLineComment();

		Assert.AreEqual("; a\n; b\n; c", editor.Text.Replace("\r\n", "\n"));

		editor.SelectAll();
		behaviors.ToggleLineComment();

		Assert.AreEqual("a\nb\nc", editor.Text.Replace("\r\n", "\n"));
	});

	[TestMethod]
	public void ToggleLineComment_UsesTheDelimiterOfTheLanguageConfiguration() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("local x = 1");
		using ScriptEditingBehaviors behaviors = new(editor, ReadLua());

		behaviors.ToggleLineComment();

		Assert.AreEqual("-- local x = 1", editor.Text);
	});

	[TestMethod]
	public void ToggleBlockComment_WrapsTheSelectionInTheBlockDelimiters() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("local x = 1");
		using ScriptEditingBehaviors behaviors = new(editor, ReadLua());

		editor.Select(6, 1);
		behaviors.ToggleBlockComment();

		StringAssert.Contains(editor.Text, "--[[");
		StringAssert.Contains(editor.Text, "]]");
	});

	[TestMethod]
	public void ALanguageWithoutComments_TogglesNothing() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("a");
		using ScriptEditingBehaviors behaviors = new(editor, LanguageConfiguration.Default);

		behaviors.ToggleLineComment();
		behaviors.ToggleBlockComment();

		Assert.AreEqual("a", editor.Text);
	});

	[TestMethod]
	public void Apply_ReplacesTheConfigurationSoTheNextCommandFollowsTheNewLanguage() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("x");
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		behaviors.ToggleLineComment();

		Assert.AreEqual("; x", editor.Text);

		behaviors.Apply(Parse(HashLanguage));
		editor.Text = "x";
		behaviors.ToggleLineComment();

		Assert.AreEqual("# x", editor.Text);
		Assert.AreEqual("#", behaviors.Configuration.Comments.LineCommentDelimiter);
	});

	[TestMethod]
	public void Apply_ChangesWhatTypingClosesToThePairsOfTheNewConfiguration() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		behaviors.Apply(Parse(HashLanguage));
		Type(editor, "[");
		Type(editor, "(");

		Assert.AreEqual("[()", editor.Text);
	});

	[TestMethod]
	public void EditLines_AppliesALineOperationToTheCaretLine() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("one\ntwo");
		using ScriptEditingBehaviors behaviors = new(editor, LanguageConfiguration.Default);

		bool changed = behaviors.EditLines(LineEditKind.DuplicateLinesDown);

		Assert.IsTrue(changed);
		Assert.AreEqual("one\none\ntwo", editor.Text.Replace("\r\n", "\n"));
	});

	[TestMethod]
	public void MoveToMatchingBracket_JumpsToThePartnerOfTheBracketAtTheCaret() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("[Level] x", caret: 0);
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		bool moved = behaviors.MoveToMatchingBracket();

		Assert.IsTrue(moved);
		Assert.IsTrue(editor.CaretOffset is 6 or 7);
	});

	[TestMethod]
	public void TrimTrailingWhitespace_RemovesTheWhitespaceAtTheEndOfEveryLine() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("a  \nb\t\nc");
		using ScriptEditingBehaviors behaviors = new(editor, LanguageConfiguration.Default);

		behaviors.TrimTrailingWhitespace();

		Assert.AreEqual("a\nb\nc", editor.Text.Replace("\r\n", "\n"));
	});

	[TestMethod]
	public void EnterAfterABlockOpens_IndentsTheNewLineByTheIndentationRulesOfTheLanguage() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("if x then\n", caret: 10);
		using ScriptEditingBehaviors behaviors = new(editor, ReadLua());

		editor.TextArea.IndentationStrategy.Required().IndentLine(editor.Document, editor.Document.GetLineByNumber(2));

		Assert.AreEqual("if x then\n\t", editor.Text.Replace("\r\n", "\n"));
	});

	[TestMethod]
	public void EnterAfterAStatement_KeepsTheIndentationOfThePreviousLine() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor("\tx = 1\n", caret: 7);
		using ScriptEditingBehaviors behaviors = new(editor, ReadLua());

		editor.TextArea.IndentationStrategy.Required().IndentLine(editor.Document, editor.Document.GetLineByNumber(2));

		Assert.AreEqual("\tx = 1\n\t", editor.Text.Replace("\r\n", "\n"));
	});

	[TestMethod]
	public void ZoomInAndOut_ChangeTheFontSizeAndRaiseZoomed() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, LanguageConfiguration.Default);

		int raised = 0;
		behaviors.ZoomChanged += (_, _) => raised++;

		double before = editor.FontSize;

		behaviors.ZoomIn();

		Assert.IsTrue(editor.FontSize > before);

		behaviors.ZoomOut();

		Assert.AreEqual(before, editor.FontSize);
		Assert.AreEqual(2, raised);
	});

	[TestMethod]
	public void IsPasteReindentEnabled_IsOnByDefaultAndFollowsTheSetting() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, LanguageConfiguration.Default);

		Assert.IsTrue(behaviors.IsPasteReindentEnabled);

		behaviors.IsPasteReindentEnabled = false;

		Assert.IsFalse(behaviors.IsPasteReindentEnabled);
	});

	[TestMethod]
	public void Dispose_RemovesTheTypingBehaviorsAndCanBeCalledTwice() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		behaviors.Dispose();
		behaviors.Dispose();
		Type(editor, "[");

		Assert.AreEqual("[", editor.Text);
	});

	[TestMethod]
	public void BackspaceBetweenAnAutoClosedPair_RemovesBothCharacters() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));
		Window window = new() { Content = editor, Left = -10000, Top = -10000, Width = 300, Height = 200, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			window.Show();
			Type(editor, "[");

			Assert.AreEqual("[]", editor.Text);
			Assert.IsTrue(EditorInput.Press(editor, Key.Back), "The key is the session's.");
			Assert.AreEqual(string.Empty, editor.Text);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TheSwitches_StopTheClosingOfAKindAtOnce() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		behaviors.AutoClosing = new ScriptAutoClosingSwitches(Brackets: false);
		Type(editor, "[");

		Assert.AreEqual("[", editor.Text, "The bracket is not closed.");

		behaviors.AutoClosing = new ScriptAutoClosingSwitches();
		Type(editor, "[");

		Assert.AreEqual("[[]", editor.Text, "The switch is on again.");
	});

	[TestMethod]
	public void ApplyingAnotherConfiguration_ChangesThePairsTheEditorCloses() => WpfTest.Run(() =>
	{
		TextEditor editor = CreateEditor();
		using ScriptEditingBehaviors behaviors = new(editor, Parse(SemicolonLanguage));

		behaviors.Apply(Parse(HashLanguage));
		Type(editor, "[");
		Type(editor, "(");

		Assert.AreEqual("[()", editor.Text, "The bracket of the first language is no pair now, the parenthesis of the second is.");
	});
}

