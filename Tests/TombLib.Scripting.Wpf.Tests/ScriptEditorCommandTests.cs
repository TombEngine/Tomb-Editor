using Microsoft.Extensions.Logging;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The commands of the view as the studio calls them (through the neutral interface), the comment commands of the old studio, and the
/// plain-text language.
/// </summary>
[TestClass]
public class ScriptEditorCommandTests
{
	private static ScriptEditorView CreateSelectedView(ScriptEditorFixture fixture, string text)
	{
		ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, text);

		view.Editor.SelectAll();

		return view;
	}

	[TestMethod]
	public void TheView_IsTheImplementationOfTheNeutralCommandInterface() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "a\nb");

		IScriptEditorCommands commands = view;

		view.Editor.CaretOffset = 2;
		commands.ToggleBookmark();

		CollectionAssert.AreEqual(new[] { 2 }, commands.BookmarkedLines.ToArray());
		Assert.IsTrue(commands.GoToNextBookmark());
	});

	[TestMethod]
	public void CommentLines_PutsTheCommentAtTheIndentationOfEachLine_AndLeavesBlankLinesAlone() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateSelectedView(fixture, "a\n\tb\n  \n    c");

		view.CommentLines();

		Assert.AreEqual("; a\n\t; b\n  \n    ; c", view.Editor.Text);
	});

	[TestMethod]
	public void CommentLines_CommentsALineThatIsCommentedAlreadyAgain() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateSelectedView(fixture, "; a\nb");

		view.CommentLines();

		Assert.AreEqual("; ; a\n; b", view.Editor.Text, "the toggle would have uncommented the first line, the command of the old studio comments it again");
	});

	[TestMethod]
	public void CommentLines_WithNoSelection_CommentsTheCaretLine() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "a\n\tb\nc");

		view.Editor.CaretOffset = 3;
		view.CommentLines();

		Assert.AreEqual("a\n\t; b\nc", view.Editor.Text);
	});

	[TestMethod]
	public void UncommentLines_RemovesOneCommentFromEachLineThatHasIt_AndKeepsTheIndentation() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateSelectedView(fixture, "; a\n\t; b\nc\n  ;d\n; ; e");

		view.UncommentLines();

		Assert.AreEqual("a\n\tb\nc\n  d\n; e", view.Editor.Text);
	});

	[TestMethod]
	public void CommentLinesThenUncommentLines_RestoreTheText() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateSelectedView(fixture, "a\n\tb\n\n    c");

		view.CommentLines();
		view.UncommentLines();

		Assert.AreEqual("a\n\tb\n\n    c", view.Editor.Text);
	});

	[TestMethod]
	public void ToggleLineComment_StaysAnExtraCommand_AtTheSmallestCommonIndentation() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateSelectedView(fixture, "a\n\tb");

		view.ToggleLineComment();

		Assert.AreEqual("; a\n; \tb", view.Editor.Text, "the delimiters line up, unlike the command of the old studio");
	});

	[TestMethod]
	public void AViewForPlainText_LogsNothing_ProbesNoFile_AndNeverHidesItsText() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ListLogger logger = new();

		using ScriptEditorView view = new("plain #1", PlainTextLanguage.Instance, fixture.Resources, new ScriptEditorServices { DocumentIdentity = new(), Logger = logger });

		// A text that is large enough to hide the editor of a language with a grammar until it is tokenized.
		view.Editor.Text = new string('x', Highlighting.SyntaxHighlightingFeature.LoadThreshold * 2);
		view.Attach(fixture.Uri, LanguageFeatures.None);

		Assert.AreEqual(0, logger.Warnings.Count, string.Join(Environment.NewLine, logger.Warnings));
		Assert.IsFalse(view.Highlighting.IsHighlighting, "no grammar, no session");
		Assert.IsFalse(view.Highlighting.IsHidden, "nothing to wait for");
		Assert.AreEqual(1.0, view.Editor.Opacity);
		Assert.AreEqual(default, view.Behaviors.Configuration.Comments);
		Assert.AreSame(PlainTextLanguage.Instance, view.ScriptLanguage);
	});

	[TestMethod]
	public void AViewForPlainText_EditsAsPlainText() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = new("plain #1", PlainTextLanguage.Instance, fixture.Resources, new ScriptEditorServices { DocumentIdentity = new() });

		view.Attach(fixture.Uri, LanguageFeatures.None);
		view.Editor.Text = "a\nb";
		view.Editor.SelectAll();
		view.CommentLines();

		Assert.AreEqual("a\nb", view.Editor.Text, "a language without a comment syntax comments nothing");

		view.Editor.Text = string.Empty;

		EditorInput.Type(view.Editor, "([\"");

		Assert.AreEqual("([\"", view.Editor.Text, "and closes no pair");
	});

	[TestMethod]
	public void ARenameToPlainText_StopsTheHighlighting_AndARenameBackStartsIt() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "a");

		Assert.IsTrue(view.Highlighting.IsHighlighting);
		Assert.AreEqual(";", view.Behaviors.Configuration.Comments.LineCommentDelimiter);

		view.Attach(fixture.Uri, LanguageFeatures.None, PlainTextLanguage.Instance);

		Assert.IsFalse(view.Highlighting.IsHighlighting);
		Assert.AreEqual(default, view.Behaviors.Configuration.Comments);

		view.Attach(fixture.Uri, LanguageFeatures.None, fixture.Language);

		Assert.IsTrue(view.Highlighting.IsHighlighting);
		Assert.AreEqual(";", view.Behaviors.Configuration.Comments.LineCommentDelimiter);
	});

	private sealed class ListLogger : ILogger
	{
		public List<string> Warnings { get; } = [];

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel >= LogLevel.Warning)
				Warnings.Add(formatter(state, exception));
		}
	}
}
