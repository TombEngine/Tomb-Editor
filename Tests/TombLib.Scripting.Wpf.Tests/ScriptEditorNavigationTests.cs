using Moq;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.Editor.Wpf.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The hooks that the editor host gives the navigation history of the workbench: the observer that reports the caret and the
/// edits, the jumps of go to definition, the follow of a rename, and the place that the workbench shows again.
/// </summary>
[TestClass]
public class ScriptEditorNavigationTests
{
	private static string Lines(int count)
		=> string.Join("\n", Enumerable.Range(1, count).Select(static number => $"line {number}"));

	private static void PutCaretOnLine(ScriptEditorView view, int line)
		=> view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(line).Offset;

	private static ScriptEditorServices WithHistory(NavigationHistory history)
		=> new() { DocumentIdentity = new(), NavigationHistory = history };

	[TestMethod]
	public void NavigationObserver_IsNullWithoutAHistoryOrBeforeAttach() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();

		using ScriptEditorView withoutHistory = fixture.CreateView(LanguageFeatures.None, Lines(10));
		using ScriptEditorView detached = fixture.CreateDetachedView(WithHistory(new NavigationHistory()));

		Assert.IsNull(withoutHistory.NavigationObserver);
		Assert.IsNull(detached.NavigationObserver);
	});

	[TestMethod]
	public void Attach_WithAHistory_CreatesTheObserverOfTheDocument() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(200), WithHistory(new NavigationHistory()));

		Assert.IsNotNull(view.NavigationObserver);
		Assert.AreEqual(fixture.Uri, view.NavigationObserver.DocumentUri);
		Assert.AreEqual(fixture.Uri, view.NavigationObserver.CreateLocation().DocumentUri);
	});

	[TestMethod]
	public void HandleActivated_ReportsThePlacesTheUserWentToSoBackBecomesAvailable() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		NavigationHistory history = new();

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(200), WithHistory(history));
		NavigationHistoryObserver observer = view.NavigationObserver.Required();

		PutCaretOnLine(view, 2);
		observer.HandleActivated();

		Assert.IsFalse(history.CanGoBack, "the first place is the starting point");

		PutCaretOnLine(view, 150);
		observer.HandleActivated();

		Assert.IsTrue(history.CanGoBack, "the place that was left is on the back list");
		Assert.IsFalse(history.CanGoForward);
	});

	[TestMethod]
	public void Back_ShowsThePlaceThatWasLeft() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		NavigationHistory history = new();

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(200), WithHistory(history));
		NavigationHistoryObserver observer = view.NavigationObserver.Required();

		PutCaretOnLine(view, 2);
		observer.HandleActivated();
		PutCaretOnLine(view, 150);
		observer.HandleActivated();

		NavigationStep? step = history.BeginBack(observer.CreateLocation());

		Assert.IsNotNull(step);
		Assert.IsNotNull(step.Target);

		view.ShowLocation(step.Target.Value, focus: false);
		step.Complete();

		Assert.AreEqual(2, view.Editor.TextArea.Caret.Line);
		Assert.IsTrue(history.CanGoForward);
	});

	[TestMethod]
	public void GoToDefinition_RecordsTheJumpWithoutACallFromTheStudio() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		NavigationHistory history = new();
		Mock<IDefinitionProvider> provider = new();

		provider.Setup(static definitions => definitions.GetDefinitionAsync(It.IsAny<DefinitionRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new DefinitionLocation(new TextPositionRange(new TextPosition(150, 0), new TextPosition(150, 4))));

		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Definitions = provider.Object }, Lines(200), WithHistory(history));

		PutCaretOnLine(view, 3);
		view.NavigationObserver.Required().HandleActivated();

		Assert.IsTrue(await view.GoToDefinitionAsync());
		Assert.AreEqual(151, view.Editor.TextArea.Caret.Line);
		Assert.IsTrue(history.CanGoBack, "the place that the jump left");
	});

	[TestMethod]
	public void Attach_WithAnotherUri_MovesTheObserverToTheNewDocument() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(200), WithHistory(new NavigationHistory()));
		NavigationHistoryObserver observer = view.NavigationObserver.Required();

		DocumentUri renamed = DocumentUri.FromLocalPath(@"C:\Scripts\renamed.txt");

		view.Attach(renamed, LanguageFeatures.None);

		Assert.AreSame(observer, view.NavigationObserver, "one observer for the life of the editor");
		Assert.AreEqual(renamed, observer.DocumentUri);
	});

	[TestMethod]
	public void ReportsTextChanges_IsTheWorkbenchsToSetSoOnlyTheFirstViewOfADocumentReports() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), WithHistory(new NavigationHistory()));

		Assert.IsTrue(view.NavigationObserver.Required().ReportsTextChanges);

		view.NavigationObserver.Required().ReportsTextChanges = false;

		Assert.IsFalse(view.NavigationObserver.Required().ReportsTextChanges);
	});

	[TestMethod]
	public void Dispose_DetachesTheObserverSoTheHistoryHearsNothingMore() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		NavigationHistory history = new();

		ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(200), WithHistory(history));
		NavigationHistoryObserver observer = view.NavigationObserver.Required();

		PutCaretOnLine(view, 2);
		observer.HandleActivated();

		view.Dispose();

		PutCaretOnLine(view, 150);
		observer.HandleActivated();

		Assert.IsFalse(history.CanGoBack, "a disposed observer reports nothing");
	});

	[TestMethod]
	public void ShowLocation_SelectsTheRangeAndPutsTheCaretOnIt() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(20));

		int offset = view.Editor.Document.GetLineByNumber(7).Offset;

		view.ShowLocation(new NavigationLocation(fixture.Uri, offset, new TextRange(offset, 4), PreferredDocumentLine: null), focus: false);

		Assert.AreEqual(7, view.Editor.TextArea.Caret.Line);
		Assert.AreEqual("line", view.Editor.SelectedText);
	});
}
