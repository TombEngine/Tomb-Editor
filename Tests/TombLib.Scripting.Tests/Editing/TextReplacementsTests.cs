using TombLib.Scripting.Editing;

namespace TombLib.Scripting.Tests.Editing;

[TestClass]
public class TextReplacementsTests
{
	[TestMethod]
	public void AReplacementWrittenWithLineFeeds_MatchesCrLfText_AndTheResultKeepsCrLf()
	{
		TextReplacementResult result = TextReplacements.Apply("a\r\nb\r\nc\r\n", [new TextReplacement("a\nb", "x\ny\nz")]);

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual("x\r\ny\r\nz\r\nc\r\n", result.Text);
	}

	[TestMethod]
	public void EachReplacement_FindsItsTextInTheResultOfTheOnesBefore()
	{
		TextReplacementResult result = TextReplacements.Apply("one two", [new TextReplacement("one", "three"), new TextReplacement("three two", "done")]);

		Assert.AreEqual("done", result.Text);
	}

	[TestMethod]
	[DataRow("missing", TextReplacementFailure.NotFound)]
	[DataRow("b", TextReplacementFailure.Ambiguous)]
	[DataRow("", TextReplacementFailure.EmptyOldText)]
	public void AReplacementThatCannotBePlaced_FailsTheWholeList_AndNamesItsIndex(string oldText, TextReplacementFailure failure)
	{
		TextReplacementResult result = TextReplacements.Apply("a b b", [new TextReplacement("a", "A"), new TextReplacement(oldText, "X")]);

		Assert.AreEqual(failure, result.Failure);
		Assert.AreEqual(1, result.FailedIndex);
		Assert.IsNull(result.Text, "No text is answered, so the first replacement is not applied alone.");
	}

	[TestMethod]
	[DataRow("a\r\nb", "x\ny", "x\r\ny")]
	[DataRow("a\nb", "x\r\ny", "x\ny")]
	[DataRow("single line", "x\r\ny", "x\ny")]
	[DataRow("a\r\nb\nc", "x\r\ny", "x\r\ny")]
	public void AWholeNewText_TakesTheLineTerminatorsOfTheTextItReplaces(string text, string newText, string expected)
		=> Assert.AreEqual(expected, TextReplacements.WithLineTerminatorsOf(text, newText));
}
