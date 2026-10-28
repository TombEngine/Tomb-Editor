using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Completion;
using Nickelony.IDEKit.LanguageFeatures.Controllers.Completion.Commit;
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
	public void Complete_AdjustsOnlyAnInsertionWithALineBreak()
	{
		RunInSta(() =>
		{
			TextEditor editor = CreateEditor("a");
			var adjustedTexts = new List<string>();

			CompletionInsertion Adjust(ITextSnapshot snapshot, int replacementOffset, CompletionInsertion insertion)
			{
				adjustedTexts.Add(insertion.Text);
				return new CompletionInsertion(insertion.Text.Replace("\n", "\n\t"), insertion.CaretOffset);
			}

			var multiLine = new CompletionData(new CompletionItem("if") { InsertText = "if\nend" }, adjustInsertion: Adjust);
			var singleLine = new CompletionData(new CompletionItem("x") { InsertText = "x" }, adjustInsertion: Adjust);

			multiLine.Complete(editor.TextArea, new TextSegment { StartOffset = 0, Length = 1 }, EventArgs.Empty);
			Assert.AreEqual("if\n\tend", editor.Text);

			editor.Text = "a";
			singleLine.Complete(editor.TextArea, new TextSegment { StartOffset = 0, Length = 1 }, EventArgs.Empty);

			Assert.AreEqual("x", editor.Text);
			CollectionAssert.AreEqual(new[] { "if\nend" }, adjustedTexts);
		});
	}

	private static TextEditor CreateEditor(string text)
		=> new() { Text = text, CaretOffset = text.Length };

	private static void Commit(TextEditor editor, CompletionItem item, int startOffset, int length)
		=> new CompletionData(item).Complete(editor.TextArea, new TextSegment { StartOffset = startOffset, Length = length }, EventArgs.Empty);
}
