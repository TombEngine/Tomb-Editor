using ICSharpCode.AvalonEdit.Folding;
using Moq;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Folding in the editor: the folds follow the provider's ranges as the text changes, a collapsed fold hides its lines and
/// stays collapsed when the folds are read again, and the editor reports the hidden ranges.
/// </summary>
[TestClass]
public class ScriptEditorFoldingTests
{
	private const string Sections = "[First]\na=1\nb=2\n[Second]\nc=3\nd=4\n[Third]\ne=5";

	// A fake language service: a section runs from its header to the line before the next header.
	private static Mock<IFoldingRangeProvider> CreateSectionProvider()
	{
		Mock<IFoldingRangeProvider> provider = new();

		provider.Setup(static folds => folds.GetFoldingRangesAsync(It.IsAny<FoldingRangeRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((FoldingRangeRequest request, CancellationToken _) => (IReadOnlyList<FoldingRange>?)FindSections(request.DocumentText));

		return provider;
	}

	private static List<FoldingRange> FindSections(string text)
	{
		string[] lines = text.Split('\n');
		List<FoldingRange> ranges = [];
		int start = -1;

		for (int i = 0; i <= lines.Length; i++)
		{
			bool isHeader = i < lines.Length && lines[i].StartsWith('[');

			if ((isHeader || i == lines.Length) && start >= 0 && i - 1 > start)
				ranges.Add(new FoldingRange(start, i - 1));

			if (isHeader)
				start = i;
		}

		return ranges;
	}

	private static FoldingManager GetManager(ScriptEditorView view)
		=> (FoldingManager)view.Editor.TextArea.GetService(typeof(FoldingManager)).Required();

	private static async Task WaitForFoldsAsync(ScriptEditorView view, int count)
		=> await WpfTest.WaitUntilAsync(() => GetManager(view).AllFoldings.Count() == count, because: $"{count} folds");

	private static ScriptEditorView CreateShownView(ScriptEditorFixture fixture, IFoldingRangeProvider provider, string text = Sections)
	{
		ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Folding = provider }, text);

		fixture.Show(view);

		return view;
	}

	private static bool IsLineShown(ScriptEditorView view, int lineNumber)
	{
		view.Editor.TextArea.TextView.EnsureVisualLines();

		// A collapsed fold joins its lines to the visual line of its header, so a line is on show when it starts its own visual line.
		return view.Editor.TextArea.TextView.GetVisualLine(lineNumber)?.FirstDocumentLine.LineNumber == lineNumber;
	}

	[TestMethod]
	public void Folds_AreTheRangesOfTheProviderFromTheHeaderToTheLastLine() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, CreateSectionProvider().Object);

		await WaitForFoldsAsync(view, 3);

		FoldingSection[] folds = [.. GetManager(view).AllFoldings.OrderBy(static fold => fold.StartOffset)];
		var document = view.Editor.Document;

		// A fold keeps its header on show: it starts at the end of the first line, so the collapsed header is still there.
		Assert.AreEqual(document.GetLineByNumber(1).EndOffset, folds[0].StartOffset);
		Assert.AreEqual(document.GetLineByNumber(3).EndOffset, folds[0].EndOffset);
		Assert.AreEqual(document.GetLineByNumber(4).EndOffset, folds[1].StartOffset);
		Assert.AreEqual(document.GetLineByNumber(6).EndOffset, folds[1].EndOffset);
		Assert.IsTrue(folds.All(static fold => !fold.IsFolded), "nothing is collapsed until the user collapses it");
	});

	[TestMethod]
	public void CollapsingAFold_HidesItsLinesAndTheEditorReportsTheRange() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, CreateSectionProvider().Object);

		await WaitForFoldsAsync(view, 3);

		Assert.IsTrue(IsLineShown(view, 2));
		Assert.AreEqual(0, view.Editor.GetCodeEditor().FoldedRanges.Count);

		FoldingSection first = GetManager(view).AllFoldings.OrderBy(static fold => fold.StartOffset).First();

		first.IsFolded = true;

		Assert.IsFalse(IsLineShown(view, 2), "the first line of the body is hidden");
		Assert.IsFalse(IsLineShown(view, 3), "the last line of the body is hidden");
		Assert.IsTrue(IsLineShown(view, 1), "the header stays");
		Assert.IsTrue(IsLineShown(view, 4), "the next section stays");
		Assert.AreEqual(1, view.Editor.GetCodeEditor().FoldedRanges.Count);
		Assert.AreEqual(first.StartOffset, view.Editor.GetCodeEditor().FoldedRanges[0].Offset);

		first.IsFolded = false;

		Assert.IsTrue(IsLineShown(view, 2));
		Assert.AreEqual(0, view.Editor.GetCodeEditor().FoldedRanges.Count);
	});

	[TestMethod]
	public void Folds_FollowTheTextAsSectionsAreAddedAndRemoved() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, CreateSectionProvider().Object);

		await WaitForFoldsAsync(view, 3);

		view.Editor.Document.Insert(view.Editor.Document.TextLength, "\n[Fourth]\nf=6\ng=7");

		await WaitForFoldsAsync(view, 4);

		// Take the second section out: the header and its two lines.
		var document = view.Editor.Document;

		document.Remove(document.GetLineByNumber(4).Offset, document.GetLineByNumber(7).Offset - document.GetLineByNumber(4).Offset);

		await WaitForFoldsAsync(view, 3);

		Assert.IsFalse(view.Editor.Text.Contains("[Second]", StringComparison.Ordinal));
	});

	[TestMethod]
	public void ACollapsedFold_StaysCollapsedWhenTheFoldsAreReadAgain() => WpfTest.Run(async () =>
	{
		Mock<IFoldingRangeProvider> provider = CreateSectionProvider();

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, provider.Object);

		await WaitForFoldsAsync(view, 3);

		GetManager(view).AllFoldings.OrderBy(static fold => fold.StartOffset).First().IsFolded = true;

		int requests = provider.Invocations.Count;

		// Typing in the last section changes the text, which asks the provider again; the first section is where it was.
		view.Editor.Document.Insert(view.Editor.Document.TextLength, "x");

		await WpfTest.WaitUntilAsync(() => provider.Invocations.Count > requests, because: "the provider to be asked again");
		await WpfTest.SettleAsync();

		Assert.AreEqual(3, GetManager(view).AllFoldings.Count());
		Assert.IsTrue(GetManager(view).AllFoldings.OrderBy(static fold => fold.StartOffset).First().IsFolded, "the collapse of the user is not undone by a refresh");
		Assert.IsFalse(IsLineShown(view, 2));
	});

	[TestMethod]
	public void AProviderThatFindsNothing_LeavesNoFoldAndAFailingOneKeepsTheFoldsThereWere() => WpfTest.Run(async () =>
	{
		bool fail = false;
		Mock<IFoldingRangeProvider> provider = new();

		provider.Setup(static folds => folds.GetFoldingRangesAsync(It.IsAny<FoldingRangeRequest>(), It.IsAny<CancellationToken>()))
			.Returns((FoldingRangeRequest request, CancellationToken _) => fail
				? Task.FromException<IReadOnlyList<FoldingRange>?>(new InvalidOperationException("The service stopped."))
				: Task.FromResult<IReadOnlyList<FoldingRange>?>(FindSections(request.DocumentText)));

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, provider.Object);

		await WaitForFoldsAsync(view, 3);

		fail = true;

		view.Editor.Document.Insert(view.Editor.Document.TextLength, "y");

		await WpfTest.SettleAsync();

		Assert.AreEqual(3, GetManager(view).AllFoldings.Count(), "a failed request changes nothing and never throws");

		fail = false;
		view.Editor.Text = "no sections at all";

		await WaitForFoldsAsync(view, 0);
	});
}
