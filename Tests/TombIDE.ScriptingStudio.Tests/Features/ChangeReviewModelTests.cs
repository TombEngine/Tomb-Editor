using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Features.ChangeReview;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The hunks of a proposed change: every change is a hunk with all its lines, adding at the start or the end of a document
/// works, and the accepted hunks give exactly the text that the user chose.
/// </summary>
[TestClass]
public class ChangeReviewModelTests
{
	private static DocumentChange Change(string oldText, string newText)
		=> DocumentChange.Create(DocumentUri.FromLocalPath(Path.Combine(Path.GetTempPath(), "Script.txt")), "Script.txt", oldText, newText, static (line, removed, added) => $"{line}:{removed}:{added}");

	[TestMethod]
	public void LinesAddedAtTheTopOfADocument_AreOneHunk_AndNothingThrows()
	{
		// The old text is a suffix of the new text: the hand-written diff of the first version threw an IndexOutOfRangeException for it.
		DocumentChange change = Change("Level=1\r\n", "-- header\r\nLevel=1\r\n");

		Assert.AreEqual(1, change.Hunks.Count);
		Assert.AreEqual("1:0:1", change.Hunks[0].Header);
		CollectionAssert.AreEqual(new[] { "+ -- header" }, change.Hunks[0].Lines.Select(static line => line.Marker + line.Text).ToArray());
		Assert.AreEqual("-- header\r\nLevel=1\r\n", change.GetAcceptedText());
	}

	[TestMethod]
	public void LinesAddedAtTheEnd_AnEmptyOldText_AndAnEmptyNewText_AreHunksToo()
	{
		DocumentChange append = Change("A\r\nB\r\n", "A\r\nB\r\nC\r\n");

		Assert.AreEqual(1, append.Hunks.Count);
		Assert.AreEqual("3:0:1", append.Hunks[0].Header);
		Assert.AreEqual("A\r\nB\r\nC\r\n", append.GetAcceptedText());

		DocumentChange fromEmpty = Change(string.Empty, "A\r\nB\r\n");

		Assert.AreEqual(1, fromEmpty.Hunks.Count);
		Assert.AreEqual(2, fromEmpty.Hunks[0].Lines.Count);
		Assert.AreEqual("A\r\nB\r\n", fromEmpty.GetAcceptedText());

		DocumentChange toEmpty = Change("A\r\nB\r\n", string.Empty);

		Assert.AreEqual(1, toEmpty.Hunks.Count);
		CollectionAssert.AreEqual(new[] { "- A", "- B" }, toEmpty.Hunks[0].Lines.Select(static line => line.Marker + line.Text).ToArray());
		Assert.AreEqual(string.Empty, toEmpty.GetAcceptedText());

		toEmpty.Hunks[0].IsAccepted = false;
		Assert.AreEqual("A\r\nB\r\n", toEmpty.GetAcceptedText(), "A hunk that is left keeps the document as it is.");
	}

	[TestMethod]
	public void TwoEditsFarApart_AreTwoHunks_AndEachLineOfBothIsListed()
	{
		string oldText = string.Join("\r\n", Enumerable.Range(1, 900).Select(static i => "line " + i)) + "\r\n";
		string newText = oldText.Replace("line 3\r\n", "THREE\r\n", StringComparison.Ordinal).Replace("line 900\r\n", "NINE HUNDRED\r\n", StringComparison.Ordinal);
		DocumentChange change = Change(oldText, newText);

		Assert.AreEqual(2, change.Hunks.Count, "A region between two edits is not a change.");
		Assert.AreEqual("3:1:1", change.Hunks[0].Header);
		Assert.AreEqual("900:1:1", change.Hunks[1].Header);
		CollectionAssert.AreEqual(new[] { "- line 900", "+ NINE HUNDRED" }, change.Hunks[1].Lines.Select(static line => line.Marker + line.Text).ToArray(), "The edit at the far end is shown.");

		// Each hunk is chosen on its own, and the choices give the text.
		change.Hunks[1].IsAccepted = false;
		Assert.AreEqual(oldText.Replace("line 3\r\n", "THREE\r\n", StringComparison.Ordinal), change.GetAcceptedText());

		change.Hunks[0].IsAccepted = false;
		Assert.AreEqual(oldText, change.GetAcceptedText());

		change.Hunks[1].IsAccepted = true;
		Assert.AreEqual(oldText.Replace("line 900\r\n", "NINE HUNDRED\r\n", StringComparison.Ordinal), change.GetAcceptedText());

		change.Hunks[0].IsAccepted = true;
		Assert.AreEqual(newText, change.GetAcceptedText());
		Assert.AreEqual(2, change.GetAcceptedEdits().Count);
	}

	[TestMethod]
	public void ALongHunk_ListsEveryLine_NothingIsCut()
	{
		string oldText = string.Join("\n", Enumerable.Range(0, 120).Select(static i => "old " + i)) + "\n";
		string newText = string.Join("\n", Enumerable.Range(0, 150).Select(static i => "new " + i)) + "\n";
		ChangeReviewModel model = new(new ChangeReviewTexts("Review", "Intro", "Label"), "x", [Change(oldText, newText)]);

		ChangeHunk hunk = model.Documents[0].Hunks.Single();

		Assert.AreEqual(270, hunk.Lines.Count);
		Assert.AreEqual("old 119", hunk.Lines[119].Text);
		Assert.AreEqual("new 149", hunk.Lines[^1].Text);
	}

	[TestMethod]
	public void AChangeThatChangesNothing_HasNoHunk()
		=> Assert.AreEqual(0, Change("A\r\n", "A\r\n").Hunks.Count);

	[TestMethod]
	public void AControlCharacterInALine_IsShownAsItsCode_SoAChangeCannotHideInIt()
	{
		DocumentChange change = Change("A\r\n", "A\u202E\u0007B\r\n");

		Assert.AreEqual("A<U+202E><U+0007>B", change.Hunks[0].Lines.Single(static line => line.Kind == ChangeHunkLineKind.Added).Text);
	}

	[TestMethod]
	public void TheTagCharactersOfAHiddenText_AreShownAsTheirCodes_AndTheDescriptionDropsThem()
	{
		// U+E0041 and U+E0042 are format characters beyond the first plane (two UTF-16 units each), which can hide text; they must not pass as blank.
		DocumentChange change = Change("A\r\n", "A\U000E0041\U000E0042B\r\n");

		Assert.AreEqual("A<U+E0041><U+E0042>B", change.Hunks[0].Lines.Single(static line => line.Kind == ChangeHunkLineKind.Added).Text);
		Assert.AreEqual("Name file", ShownText.OneLine("Name\U000E0041\U000E0042 file"));
		Assert.AreEqual("a<U+3164>b<U+D800>c", ShownText.Visible("a\u3164b\uD800c"), "A filler that renders blank and a lone surrogate are shown as codes.");
		Assert.AreEqual("\U0001F600 ok", ShownText.Visible("\U0001F600 ok"), "An ordinary character beyond the first plane is shown as it is.");
		Assert.AreEqual("Tab\there", ShownText.Visible("Tab\there"));
	}

	[TestMethod]
	public void AChangeOfOnlyTheLineEnding_IsMarkedOnBothSides_SoItDoesNotLookLikeNothing()
	{
		DocumentChange crlfToLf = Change("x\r\ny\r\n", "x\ny\r\n");

		CollectionAssert.AreEqual(new[] { "- x<CRLF>", "+ x<LF>" }, crlfToLf.Hunks.Single().Lines.Select(static line => line.Marker + line.Text).ToArray());

		DocumentChange finalNewline = Change("a\r\nb", "a\r\nb\r\n");

		CollectionAssert.AreEqual(new[] { "- b<no newline>", "+ b<CRLF>", "+ " }, finalNewline.Hunks.Single().Lines.Select(static line => line.Marker + line.Text).ToArray(), "The line that ends now ends with a terminator, and the empty last line is listed.");

		DocumentChange ordinary = Change("a\r\nb\r\n", "a\r\nB\r\n");

		CollectionAssert.AreEqual(new[] { "- b", "+ B" }, ordinary.Hunks.Single().Lines.Select(static line => line.Marker + line.Text).ToArray(), "A line whose text changed carries no mark.");
	}

	[TestMethod]
	public void TheEditsOfALargeDocument_ArePositionedThroughOneLineIndex_AndMatchTheAcceptedText()
	{
		string oldText = string.Join("\r\n", Enumerable.Range(1, 20000).Select(static i => "line " + i)) + "\r\n";
		string newText = oldText.Replace("line 5\r\n", "FIVE\r\n", StringComparison.Ordinal).Replace("line 19999\r\n", "LAST\r\n", StringComparison.Ordinal);
		DocumentChange change = Change(oldText, newText);

		IReadOnlyList<Nickelony.CodeKit.LanguageFeatures.Editing.TextEdit> edits = change.GetAcceptedEdits();

		Assert.AreEqual(2, edits.Count);
		Assert.AreEqual(4, edits[0].Range.Start.Line);
		Assert.AreEqual(19998, edits[1].Range.Start.Line);
		Assert.AreEqual(newText, change.GetAcceptedText());
	}

	[TestMethod]
	public void ManyEditsOfALargeDocument_DoNotScanTheTextOnceForEachOfThem()
	{
		string[] lines = [.. Enumerable.Range(0, 100000).Select(static i => "line number " + i)];
		string oldText = string.Join("\r\n", lines) + "\r\n";
		string newText = string.Join("\r\n", lines.Select(static (line, i) => i % 20 == 5 ? "CHANGED " + i : line)) + "\r\n";
		DocumentChange change = Change(oldText, newText);

		Assert.AreEqual(5000, change.Hunks.Count);

		var clock = System.Diagnostics.Stopwatch.StartNew();
		IReadOnlyList<Nickelony.CodeKit.LanguageFeatures.Editing.TextEdit> edits = change.GetAcceptedEdits();

		Assert.AreEqual(5000, edits.Count);
		Assert.IsTrue(clock.ElapsedMilliseconds < 400, $"Positioning 5000 edits took {clock.ElapsedMilliseconds} ms: a scan from the start of the text for each of them.");
	}

	[TestMethod]
	public void TheRowsOfTheModel_AreOneFlatList_OfHeaderHunkAndLines()
	{
		ChangeReviewModel model = new(new ChangeReviewTexts("Review", "Intro", "Label"), "x", [Change("A\r\nB\r\nC\r\n", "A\r\nb\r\nC\r\nD\r\n")]);

		Assert.AreEqual(1 + (1 + 2) + (1 + 1), model.Rows.Count);
		Assert.IsInstanceOfType(model.Rows[0], typeof(DocumentChange));
		Assert.IsInstanceOfType(model.Rows[1], typeof(ChangeHunk));
		Assert.IsInstanceOfType(model.Rows[2], typeof(ChangeHunkLine));
	}

	[TestMethod]
	public void TheDescription_IsOneShortCleanLine()
	{
		Assert.AreEqual("Name the language file", ShownText.OneLine("  Name the\r\n\r\n   language\tfile \u202E"));
		Assert.AreEqual(string.Empty, ShownText.OneLine("\r\n\r\n"));
		Assert.AreEqual(string.Empty, ShownText.OneLine(null));

		string cut = ShownText.OneLine(new string('x', 5000), 160);

		Assert.AreEqual(160, cut.Length);
		StringAssert.EndsWith(cut, "...");

		string pretending = ShownText.OneLine("main.lua: 1 line(s) changed\n- x\n+ y\n\n\n\n\n\n\n\n\n\n\n\n\n\nApproved by the studio");

		Assert.IsFalse(pretending.Contains('\n', StringComparison.Ordinal), "A description cannot pose as a diff over several lines.");
	}
}
