using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.UI.Completion;
using static TombLib.Tests.WPFTestHelper;

namespace TombLib.Tests;

[TestClass]
public class LuaCompletionDataTests
{
	[TestMethod]
	public void Complete_ReplacesTheCompletionSegmentWithTheInsertText()
	{
		RunInSta(() =>
		{
			TextEditor editor = CreateEditor("local x = pri");

			Commit(editor, new CompletionItem("print") { InsertText = "print" }, startOffset: 10, length: 3);

			Assert.AreEqual("local x = print", editor.Text);
			Assert.AreEqual(15, editor.CaretOffset);
		});
	}

	[TestMethod]
	public void Complete_UsesTheInsertRangeOfTheTextEdit()
	{
		RunInSta(() =>
		{
			TextEditor editor = CreateEditor("abcdef");
			var item = new CompletionItem("xyz")
			{
				InsertText = "xyz",
				TextEdit = new CompletionTextEdit(new TextRange(2, 1), new TextRange(2, 3)) { NewText = "XYZ" }
			};

			Commit(editor, item, startOffset: 1, length: 2);

			Assert.AreEqual("abXYZdef", editor.Text);
		});
	}

	[TestMethod]
	public void Complete_AppliesTheAdditionalTextEditsInOneUndoStep()
	{
		RunInSta(() =>
		{
			TextEditor editor = CreateEditor("pri");
			var item = new CompletionItem("print")
			{
				InsertText = "print",
				AdditionalTextEdits = [new CompletionTextEdit(new TextRange(0, 0)) { NewText = "local io = 1\n" }]
			};

			Commit(editor, item, startOffset: 0, length: 3);

			Assert.AreEqual("local io = 1\nprint", editor.Text);

			editor.Undo();

			Assert.AreEqual("pri", editor.Text);
		});
	}

	[TestMethod]
	public void Complete_WhenTheItemIsNoLongerCurrent_InsertsNothing()
	{
		RunInSta(() =>
		{
			TextEditor editor = CreateEditor("pri");
			var item = new CompletionItem("print") { InsertText = "print" };
			var data = new CompletionData(item, canApplyItem: _ => false);

			data.Complete(editor.TextArea, new TextSegment { StartOffset = 0, Length = 3 }, EventArgs.Empty);

			Assert.AreEqual("pri", editor.Text);
		});
	}

	[TestMethod]
	public void Complete_MultiLineInsertionOnAnIndentedLine_IndentsTheContinuationLinesOnce()
	{
		RunInSta(() =>
		{
			TextEditor editor = CreateIndentedEditor();

			// The shape LuaLS sends for a keyword: the body is one tab deep and the closing keyword has no indentation.
			var data = new CompletionData(new CompletionItem("if") { InsertText = "if condition then\r\n\t\r\nend" });

			data.Complete(editor.TextArea, new TextSegment { StartOffset = 7, Length = 2 }, EventArgs.Empty);

			Assert.AreEqual("x\r\n    if condition then\r\n        \r\n    end", editor.Text);
			Assert.AreEqual(editor.Text.Length, editor.CaretOffset);
		});
	}

	[TestMethod]
	public void Complete_MultiLineSnippetOnAnIndentedLine_IndentsTheContinuationLinesOnce()
	{
		RunInSta(() =>
		{
			TextEditor editor = CreateIndentedEditor();

			var data = new CompletionData(new CompletionItem("if")
			{
				InsertText = "if ${1:condition} then\n\t$0\nend",
				InsertTextFormat = CompletionInsertTextFormat.Snippet
			});

			data.Complete(editor.TextArea, new TextSegment { StartOffset = 7, Length = 2 }, EventArgs.Empty);

			Assert.AreEqual("x\r\n    if condition then\r\n        \r\n    end", editor.Text);
		});
	}

	private static TextEditor CreateIndentedEditor()
	{
		TextEditor editor = CreateEditor("x\r\n    if");
		editor.Options.ConvertTabsToSpaces = true;
		editor.Options.IndentationSize = 4;
		return editor;
	}
	private static TextEditor CreateEditor(string text)
		=> new() { Text = text, CaretOffset = text.Length };

	private static void Commit(TextEditor editor, CompletionItem item, int startOffset, int length)
		=> new CompletionData(item).Complete(editor.TextArea, new TextSegment { StartOffset = startOffset, Length = length }, EventArgs.Empty);
}
