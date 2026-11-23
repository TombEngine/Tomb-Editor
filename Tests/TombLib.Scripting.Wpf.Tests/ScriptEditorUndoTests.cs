using Moq;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.Documents.Views.Editing;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Undo and redo in the editor: typing, an edit of the language (formatting) and an edit that the document store applies
/// (what a rename or a quick fix does through the workbench), which must land in the one undo history of the editor, each as one
/// step and in the order it happened.
/// </summary>
[TestClass]
public class ScriptEditorUndoTests
{
	private static readonly DocumentOpenOptions s_openOptions = new()
	{
		NoBomEncodings = [TextEncoding.Utf8],
		NewFileFormat = new TextFileFormat(TextEncoding.Utf8, HasBom: false, LineTerminatorStyle.Lf)
	};

	private static string Normalize(string text)
		=> text.Replace("\r\n", "\n", StringComparison.Ordinal);

	private static void UndoEverything(ScriptEditorView view)
	{
		while (view.Editor.CanUndo)
			view.Editor.Undo();
	}

	// A document store and the coordinator that keeps the views of the store in step, as the workbench has them.
	internal sealed class StoreHost : IAsyncDisposable
	{
		public StoreHost()
		{
			Store = new DocumentStore(new LocalDocumentFileSystem());
			Coordinator = new DocumentViewCoordinator(Store, UiDispatcher.FromCurrent());
			Applier = new WorkspaceEditApplier(Coordinator);
		}

		public DocumentStore Store { get; }

		public DocumentViewCoordinator Coordinator { get; }

		public WorkspaceEditApplier Applier { get; }

		// The studio decides what counts as applied; the tests count an apply that came back.
		private async Task<bool> ApplyAsync(WorkspaceEdit edit)
		{
			await Applier.ApplyAsync(edit);

			return true;
		}

		public DocumentUri CreateDocument(string text)
			=> Store.CreateUntitled(text, s_openOptions).Snapshot.Required().DocumentUri;

		public async Task<ScriptEditorView> OpenAsync(ScriptEditorFixture fixture, DocumentUri uri, LanguageFeatures? features = null)
		{
			ScriptEditorView view = fixture.CreateDetachedView(new ScriptEditorServices { DocumentIdentity = new(), ApplyEditAsync = ApplyAsync });

			DocumentViewCoordinatorOpenResult attached = await view.OpenAsync(Coordinator, uri, features ?? LanguageFeatures.None);

			Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.Opened, attached.Outcome);

			return view;
		}

		public async ValueTask DisposeAsync()
		{
			await Coordinator.DisposeAsync();
			await Store.DisposeAsync();
		}
	}

	private static WorkspaceEdit Replace(DocumentUri uri, int line, int startColumn, int endColumn, string text)
		=> new([new TextDocumentEdit(uri, [new TextEdit(new TextPositionRange(new TextPosition(line, startColumn), new TextPosition(line, endColumn)), text)])]);

	[TestMethod]
	public void Typing_CanBeUndoneAndRedone() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "start");

		view.Editor.CaretOffset = 5;
		view.Editor.Document.UndoStack.ClearAll();

		EditorInput.Type(view.Editor, " more");

		Assert.AreEqual("start more", view.Editor.Text);

		UndoEverything(view);

		Assert.AreEqual("start", view.Editor.Text);
		Assert.IsTrue(view.Editor.CanRedo);

		while (view.Editor.CanRedo)
			view.Editor.Redo();

		Assert.AreEqual("start more", view.Editor.Text);
	});

	[TestMethod]
	public void FormatDocument_IsOneUndoStepEvenWithSeveralEdits() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		Mock<IFormattingProvider> provider = new();

		provider.Setup(static formatter => formatter.GetFormattingEditsAsync(It.IsAny<FormattingRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new WorkspaceEdit([
				new TextDocumentEdit(fixture.Uri, [
					new TextEdit(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 5)), "x = 1"),
					new TextEdit(new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 5)), "y = 2"),
					new TextEdit(new TextPositionRange(new TextPosition(2, 0), new TextPosition(2, 5)), "z = 3")
				])
			]));

		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Formatting = provider.Object }, "x=1  \ny=2  \nz=3  ");

		view.Editor.Document.UndoStack.ClearAll();

		Assert.AreEqual(FormattingOutcome.Applied, await view.FormatDocumentAsync());
		Assert.AreEqual("x = 1\ny = 2\nz = 3", Normalize(view.Editor.Text));

		view.Editor.Undo();

		Assert.AreEqual("x=1  \ny=2  \nz=3  ", Normalize(view.Editor.Text), "one undo takes back the whole format");
		Assert.IsFalse(view.Editor.CanUndo);

		view.Editor.Redo();

		Assert.AreEqual("x = 1\ny = 2\nz = 3", Normalize(view.Editor.Text), "and one redo does it again");
	});

	[TestMethod]
	public void AnEditOfTheStore_ReachesTheEditorAsOneUndoStepBetweenTheTyping() => WpfTest.Run(async () =>
	{
		await using StoreHost host = new();
		using ScriptEditorFixture fixture = new();
		DocumentUri uri = host.CreateDocument("alpha beta\ngamma");
		using ScriptEditorView view = await host.OpenAsync(fixture, uri);

		Assert.AreEqual("alpha beta\ngamma", Normalize(view.Editor.Text));

		view.Editor.Document.UndoStack.ClearAll();

		// Typing, then an edit that the store applies (a rename across the workbench), then typing again.
		view.Editor.CaretOffset = view.Editor.Document.TextLength;
		EditorInput.Type(view.Editor, "!");

		Assert.AreEqual("alpha beta\ngamma!", Normalize(view.Editor.Text));

		WorkspaceEditApplyResult applied = await host.Applier.ApplyAsync(Replace(uri, 0, 6, 10, "BETA"));

		Assert.IsNotNull(applied);
		Assert.AreEqual("alpha BETA\ngamma!", Normalize(view.Editor.Text), "the store's edit shows in the editor");

		EditorInput.Type(view.Editor, "?");

		Assert.AreEqual("alpha BETA\ngamma!?", Normalize(view.Editor.Text));

		view.Editor.Undo();

		Assert.AreEqual("alpha BETA\ngamma!", Normalize(view.Editor.Text), "the last typing goes first");

		view.Editor.Undo();

		Assert.AreEqual("alpha beta\ngamma!", Normalize(view.Editor.Text), "then the edit of the store, in one step");

		view.Editor.Undo();

		Assert.AreEqual("alpha beta\ngamma", Normalize(view.Editor.Text), "then the typing before it");
	});

	[TestMethod]
	public void AnEditOfTheStore_KeepsTheCaretAndTheTextAroundItAndTheDocumentCountsAsChanged() => WpfTest.Run(async () =>
	{
		await using StoreHost host = new();
		using ScriptEditorFixture fixture = new();
		DocumentUri uri = host.CreateDocument("one\ntwo\nthree");
		using ScriptEditorView view = await host.OpenAsync(fixture, uri);

		view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(3).Offset + 2;

		_ = await host.Applier.ApplyAsync(Replace(uri, 0, 0, 3, "ONE"));

		Assert.AreEqual("ONE\ntwo\nthree", Normalize(view.Editor.Text));
		Assert.AreEqual(view.Editor.Document.GetLineByNumber(3).Offset + 2, view.Editor.CaretOffset, "an edit above the caret moves nothing under it");
		Assert.IsTrue(view.Editor.CanUndo);
		Assert.IsTrue(host.Store.TryGetSnapshot(uri, out DocumentSnapshot? snapshot) && snapshot.Required().IsDirty, "the store holds the edit as an unsaved change");
	});
}
