using Moq;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.DocumentHighlights;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TextRange = Nickelony.CodeKit.Text.TextRange;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// What the editor draws over the text: the squiggles of the diagnostics, the fading and the strike-through of their tags, and
/// the marks of the document highlights. Each test renders the text view before and after and says where the pixels changed, so
/// "drawn under the range and nowhere else" is a measurement and not a guess.
/// </summary>
[TestClass]
public class ScriptEditorRenderingTests
{
	private const string Text = "foo bar baz qux\nsecond line of text";

	// How far from the range a drawn pixel may be, for the rounding of the glyph edges and the width of a squiggle wave.
	private const double Slack = 3.0;

	private static Mock<IDiagnosticsSource> CreateSource()
	{
		Mock<IDiagnosticsSource> source = new();

		source.Setup(static diagnostics => diagnostics.GetDiagnostics(It.IsAny<DocumentUri>())).Returns(DiagnosticsSnapshot.Empty);

		return source;
	}

	private static void Publish(Mock<IDiagnosticsSource> source, DocumentUri uri, params Diagnostic[] diagnostics)
		=> source.Raise(static diagnostics => diagnostics.DiagnosticsUpdated += null, source.Object, new DiagnosticsUpdatedEventArgs(uri, diagnostics, null));

	private static ScriptEditorView CreateShownView(ScriptEditorFixture fixture, LanguageFeatures features)
	{
		ScriptEditorView view = fixture.CreateView(features, Text);

		fixture.Show(view);

		return view;
	}

	private static async Task LetItRenderAsync()
		=> await WpfTest.IdleAsync();

	private static void AssertInside(Rect difference, Rect span, string what)
	{
		Assert.IsFalse(difference.IsEmpty, $"{what}: nothing was drawn");
		Assert.IsTrue(
			difference.Left >= span.Left - Slack && difference.Right <= span.Right + Slack && difference.Top >= span.Top - Slack && difference.Bottom <= span.Bottom + Slack,
			$"{what}: drawn at {difference} but the range is at {span}");
	}

	// The upper part of a line, where the glyphs are and where the marks under the text are not.
	private static Rect TextBand(Rect span)
		=> new(span.Left, span.Top, span.Width, span.Height * 0.7);

	private static void AssertSameInk(EditorRendering before, EditorRendering after, Rect area, string what)
	{
		long expected = before.GetInk(area);
		long actual = after.GetInk(area);

		Assert.IsTrue(Math.Abs(actual - expected) <= expected * 0.05, $"{what} is not touched: {actual} of {expected}");
	}

	[TestMethod]
	public void Diagnostic_IsUnderlinedUnderItsRangeAndNowhereElse() => WpfTest.Run(async () =>
	{
		Mock<IDiagnosticsSource> source = CreateSource();

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { DiagnosticsSource = source.Object });

		await LetItRenderAsync();

		EditorRendering plain = EditorRendering.Capture(view.Editor);

		Publish(source, fixture.Uri, new Diagnostic(DiagnosticSeverity.Error, "Unknown command", new TextRange(4, 3)));

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().FindAt(5) is not null, because: "the diagnostic");
		await LetItRenderAsync();

		Rect difference = EditorRendering.Capture(view.Editor).GetDifference(plain);
		Rect span = EditorRendering.GetSpan(view.Editor, 4, 3);

		AssertInside(difference, span, "the squiggle");
		Assert.IsTrue(difference.Top > span.Top + (span.Height / 2.0), $"the squiggle sits in the lower half of the line: {difference} in {span}");
	});

	[TestMethod]
	public void Diagnostic_Removed_LeavesNoSquiggle() => WpfTest.Run(async () =>
	{
		Mock<IDiagnosticsSource> source = CreateSource();

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { DiagnosticsSource = source.Object });

		await LetItRenderAsync();

		EditorRendering plain = EditorRendering.Capture(view.Editor);

		Publish(source, fixture.Uri, new Diagnostic(DiagnosticSeverity.Warning, "Careful", new TextRange(0, 3)));

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().FindAt(1) is not null, because: "the diagnostic");
		await LetItRenderAsync();

		Assert.IsFalse(EditorRendering.Capture(view.Editor).GetDifference(plain).IsEmpty, "the warning is drawn");

		Publish(source, fixture.Uri);

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().FindAt(1) is null, because: "the diagnostic to go");
		await LetItRenderAsync();

		Assert.IsTrue(EditorRendering.Capture(view.Editor).GetDifference(plain).IsEmpty, "the text view is as it was");
	});

	[TestMethod]
	public void Diagnostic_OfEverySeverity_IsDrawnAndTheSeveritiesLookDifferent() => WpfTest.Run(async () =>
	{
		Mock<IDiagnosticsSource> source = CreateSource();

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { DiagnosticsSource = source.Object });

		await LetItRenderAsync();

		EditorRendering plain = EditorRendering.Capture(view.Editor);
		List<EditorRendering> drawn = [];

		foreach (DiagnosticSeverity severity in new[] { DiagnosticSeverity.Error, DiagnosticSeverity.Warning, DiagnosticSeverity.Information })
		{
			Publish(source, fixture.Uri);
			Publish(source, fixture.Uri, new Diagnostic(severity, "Message", new TextRange(4, 3)));

			await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().FindAt(5)?.Severity == severity, because: $"the {severity} diagnostic");
			await LetItRenderAsync();

			EditorRendering rendering = EditorRendering.Capture(view.Editor);

			AssertInside(rendering.GetDifference(plain), EditorRendering.GetSpan(view.Editor, 4, 3), severity.ToString());
			drawn.Add(rendering);
		}

		Assert.IsFalse(drawn[0].GetDifference(drawn[1]).IsEmpty, "an error and a warning have their own colours");
		Assert.IsFalse(drawn[1].GetDifference(drawn[2]).IsEmpty, "a warning and an information have their own colours");
	});

	[TestMethod]
	public void DiagnosticTags_FadeAndStrikeThroughTheirRangeOnly() => WpfTest.Run(async () =>
	{
		Mock<IDiagnosticsSource> source = CreateSource();

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { DiagnosticsSource = source.Object });

		await LetItRenderAsync();

		EditorRendering plain = EditorRendering.Capture(view.Editor);

		Publish(source, fixture.Uri, new Diagnostic(DiagnosticSeverity.Hint, "Unused name", new TextRange(4, 3)) { Tags = DiagnosticTags.Unnecessary });

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().FindAt(5) is not null, because: "the unnecessary diagnostic");
		await LetItRenderAsync();

		// A pixel beside the range may differ too, because the text before and after it is laid out in runs of its own, so the test
		// measures the ink: the range has less of it, the words around it the same.
		Rect fadedSpan = TextBand(EditorRendering.GetSpan(view.Editor, 4, 3));
		EditorRendering faded = EditorRendering.Capture(view.Editor);

		Assert.IsTrue(faded.GetInk(fadedSpan) < plain.GetInk(fadedSpan) * 0.85, $"the unnecessary name is faded: {faded.GetInk(fadedSpan)} of {plain.GetInk(fadedSpan)}");
		AssertSameInk(plain, faded, TextBand(EditorRendering.GetSpan(view.Editor, 0, 3)), "the word before it");
		AssertSameInk(plain, faded, TextBand(EditorRendering.GetSpan(view.Editor, 8, 7)), "the words after it");

		Publish(source, fixture.Uri, new Diagnostic(DiagnosticSeverity.Hint, "Deprecated", new TextRange(8, 3)) { Tags = DiagnosticTags.Deprecated });

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().FindAt(9)?.Tags == DiagnosticTags.Deprecated, because: "the deprecated diagnostic");
		await LetItRenderAsync();

		Rect struckSpan = TextBand(EditorRendering.GetSpan(view.Editor, 8, 3));
		EditorRendering struck = EditorRendering.Capture(view.Editor);

		Assert.IsTrue(struck.GetInk(struckSpan) > plain.GetInk(struckSpan) * 1.1, $"the deprecated name has a line through it: {struck.GetInk(struckSpan)} of {plain.GetInk(struckSpan)}");
		AssertSameInk(plain, struck, TextBand(EditorRendering.GetSpan(view.Editor, 0, 7)), "the words before it");
		AssertSameInk(plain, struck, TextBand(EditorRendering.GetSpan(view.Editor, 12, 3)), "the word after it");
	});

	[TestMethod]
	public void DocumentHighlights_MarkEveryOccurrenceAndMoveWithTheCaret() => WpfTest.Run(async () =>
	{
		Mock<IDocumentHighlightProvider> provider = new();

		provider.Setup(static marks => marks.GetDocumentHighlightsAsync(It.Is<DocumentHighlightRequest>(request => request.CaretOffset <= 7), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new DocumentHighlight(new TextRange(0, 3), DocumentHighlightKind.Read), new DocumentHighlight(new TextRange(8, 3), DocumentHighlightKind.Write)]);

		provider.Setup(static marks => marks.GetDocumentHighlightsAsync(It.Is<DocumentHighlightRequest>(request => request.CaretOffset > 7), It.IsAny<CancellationToken>()))
			.ReturnsAsync([]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { DocumentHighlights = provider.Object });

		view.Editor.CaretOffset = 12;

		await WpfTest.SettleAsync();
		await LetItRenderAsync();

		EditorRendering plain = EditorRendering.Capture(view.Editor);

		view.Editor.CaretOffset = 1;

		await WpfTest.WaitUntilAsync(
			() => !EditorRendering.Capture(view.Editor).GetDifference(plain).IsEmpty,
			because: "the highlights to be drawn after the caret moved");

		Rect difference = EditorRendering.Capture(view.Editor).GetDifference(plain);
		Rect first = EditorRendering.GetSpan(view.Editor, 0, 3);
		Rect second = EditorRendering.GetSpan(view.Editor, 8, 3);

		Assert.IsTrue(difference.Left >= first.Left - Slack && difference.Right <= second.Right + Slack, $"the marks are on the two occurrences: {difference}");
		Assert.IsTrue(difference.Top >= first.Top - Slack && difference.Bottom <= first.Bottom + Slack, $"on their line only: {difference}");

		view.Editor.CaretOffset = 12;

		await WpfTest.WaitUntilAsync(
			() => EditorRendering.Capture(view.Editor).GetDifference(plain).IsEmpty,
			because: "the marks to go when the caret moved to a word with none");
	});
}
