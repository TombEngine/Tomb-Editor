using TombLib.Scripting.UI.Bases;
using static TombLib.Tests.WPFTestHelper;

namespace TombLib.Tests;

[TestClass]
public class TextEditorIndentationConversionTests
{
	[TestMethod]
	public void ConvertTabsToSpaces_ConvertsLeadingTabsInOneUndoStepAndKeepsTheCaretOnItsText()
	{
		RunInSta(() =>
		{
			using var editor = new PlainTextEditor { Text = "\tfoo\n\tbar = \"a\tb\"" };
			editor.CaretOffset = 8;

			editor.ConvertTabsToSpaces();

			// The tab inside the string stays, and the caret still follows the "a" of the second line.
			Assert.AreEqual("    foo\n    bar = \"a\tb\"", editor.Text);
			Assert.AreEqual(14, editor.CaretOffset);
			Assert.IsTrue(editor.Options.ConvertTabsToSpaces);

			editor.Undo();

			// One undo restores both lines, so the conversion was one step.
			Assert.AreEqual("\tfoo\n\tbar = \"a\tb\"", editor.Text);
		});
	}

	[TestMethod]
	public void ConvertSpacesToTabs_UsesTheIndentationSizeOfTheEditorAndMakesItIndentWithTabs()
	{
		RunInSta(() =>
		{
			using var editor = new PlainTextEditor { Text = "  foo\n    bar" };
			editor.Options.IndentationSize = 2;

			editor.ConvertSpacesToTabs();

			Assert.AreEqual("\tfoo\n\t\tbar", editor.Text);
			Assert.IsFalse(editor.Options.ConvertTabsToSpaces);
		});
	}
}
