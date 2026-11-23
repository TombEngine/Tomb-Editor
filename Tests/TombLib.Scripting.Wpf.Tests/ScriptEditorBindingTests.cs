using Moq;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System.IO;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Features;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// How a view is bound to its document and to the coordinator of the document store: one call that binds both, a rename of the
/// document that the view follows by itself, and the order in which the view leaves the coordinator when it is disposed.
/// </summary>
[TestClass]
public class ScriptEditorBindingTests
{
	private static readonly DocumentOpenOptions s_openOptions = new()
	{
		NoBomEncodings = [TextEncoding.Utf8],
		NewFileFormat = new TextFileFormat(TextEncoding.Utf8, HasBom: false, LineTerminatorStyle.Lf)
	};

	private sealed class ScriptFolder : IDisposable
	{
		private readonly string _folder = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));

		public ScriptFolder()
			=> Directory.CreateDirectory(_folder);

		public string Write(string name, string text)
		{
			string path = Path.Combine(_folder, name);

			File.WriteAllText(path, text);

			return path;
		}

		public string PathOf(string name)
			=> Path.Combine(_folder, name);

		public void Dispose()
		{
			if (Directory.Exists(_folder))
				Directory.Delete(_folder, recursive: true);
		}
	}

	private static Mock<ICompletionProvider> CreateCompletionProvider(List<DocumentUri> asked)
	{
		Mock<ICompletionProvider> provider = new();

		provider.Setup(static completion => completion.GetCompletionItemsAsync(It.IsAny<CompletionRequest>(), It.IsAny<CancellationToken>()))
			.Callback<CompletionRequest, CancellationToken>((request, _) => asked.Add(request.DocumentUri))
			.ReturnsAsync([]);

		return provider;
	}

	private static async Task<DocumentSnapshot> OpenFileAsync(ScriptEditorUndoTests.StoreHost host, string path)
	{
		DocumentOpenResult opened = await host.Store.OpenAsync(path, s_openOptions);

		Assert.IsNotNull(opened.Snapshot);

		return opened.Snapshot;
	}

	[TestMethod]
	public void OpenAsync_BindsTheViewToTheDocumentAndTheCoordinatorInOneCall() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptFolder folder = new();
		await using ScriptEditorUndoTests.StoreHost host = new();

		DocumentSnapshot snapshot = await OpenFileAsync(host, folder.Write("script.txt", "first"));
		using ScriptEditorView view = fixture.CreateDetachedView(new ScriptEditorServices { DocumentIdentity = new() });

		DocumentViewCoordinatorOpenResult result = await view.OpenAsync(host.Coordinator, snapshot.DocumentUri, LanguageFeatures.None);

		Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.Opened, result.Outcome);
		Assert.AreEqual(snapshot.DocumentUri, view.DocumentUri, "the URI of the controllers");
		Assert.AreEqual(snapshot.DocumentUri, view.DocumentView.DocumentUri, "the URI that the store opened the view with");
		Assert.IsNotNull(view.Session);
		Assert.IsTrue(host.Coordinator.IsViewAttached(view.DocumentView));
		Assert.AreEqual("first", view.Editor.Text);
	});

	[TestMethod]
	public void OpenAsync_OfADocumentThatTheStoreDoesNotHave_ReportsItAndLeavesTheCoordinator() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		await using ScriptEditorUndoTests.StoreHost host = new();

		using ScriptEditorView view = fixture.CreateDetachedView();

		DocumentViewCoordinatorOpenResult result = await view.OpenAsync(host.Coordinator, fixture.Uri, LanguageFeatures.None);

		Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.NotFound, result.Outcome);
		Assert.IsFalse(host.Coordinator.IsViewAttached(view.DocumentView));
	});

	[TestMethod]
	public void OpenAsync_ASecondTime_IsRefused() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptFolder folder = new();
		await using ScriptEditorUndoTests.StoreHost host = new();

		DocumentSnapshot snapshot = await OpenFileAsync(host, folder.Write("script.txt", "first"));
		using ScriptEditorView view = fixture.CreateDetachedView();

		await view.OpenAsync(host.Coordinator, snapshot.DocumentUri, LanguageFeatures.None);

		await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => view.OpenAsync(host.Coordinator, snapshot.DocumentUri, LanguageFeatures.None));
	});

	[TestMethod]
	public void OpenAsync_OfADisposedView_IsRefused() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		await using ScriptEditorUndoTests.StoreHost host = new();

		ScriptEditorView view = fixture.CreateDetachedView();

		view.Dispose();

		await Assert.ThrowsExceptionAsync<ObjectDisposedException>(() => view.OpenAsync(host.Coordinator, fixture.Uri, LanguageFeatures.None));
	});

	[TestMethod]
	public void ARenameInTheStore_MovesTheViewAndItsControllersToTheNewUri_WithNoCallFromTheStudio() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptFolder folder = new();
		await using ScriptEditorUndoTests.StoreHost host = new();

		List<DocumentUri> asked = [];
		Mock<ICompletionProvider> provider = CreateCompletionProvider(asked);
		DocumentSnapshot snapshot = await OpenFileAsync(host, folder.Write("old.txt", "first"));
		using ScriptEditorView view = fixture.CreateDetachedView(new ScriptEditorServices { DocumentIdentity = new() });

		await view.OpenAsync(host.Coordinator, snapshot.DocumentUri, new LanguageFeatures { Completion = provider.Object });

		ScriptEditorSession? before = view.Session;

		await view.RequestCompletionAsync();

		Assert.AreEqual(snapshot.DocumentUri, asked.Single(), "before the rename the request names the old document");

		DocumentViewCoordinatorUnblockedResult<DocumentRenameResult> renamed = await host.Coordinator.RenameAsync(
			new DocumentRenameRequest(snapshot.Identity, snapshot.OnDiskStamp, folder.PathOf("new.txt")));

		Assert.AreEqual(DocumentRenameOutcome.Renamed, renamed.StoreResult.Outcome);

		DocumentUri moved = DocumentUri.FromLocalPath(folder.PathOf("new.txt"));

		Assert.AreEqual(moved, view.DocumentUri);
		Assert.AreEqual(moved, view.DocumentView.DocumentUri);
		Assert.AreNotSame(before, view.Session, "the controllers are built again for the new document");

		asked.Clear();

		await view.RequestCompletionAsync();

		Assert.AreEqual(moved, asked.Single(), "after the rename the request names the new document");
	});

	[TestMethod]
	public void Dispose_LeavesTheCoordinatorFirst_SoItNeverTouchesAViewThatIsGone() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptFolder folder = new();
		await using ScriptEditorUndoTests.StoreHost host = new();

		DocumentSnapshot snapshot = await OpenFileAsync(host, folder.Write("old.txt", "first"));
		ScriptEditorView view = fixture.CreateDetachedView(new ScriptEditorServices { DocumentIdentity = new() });

		await view.OpenAsync(host.Coordinator, snapshot.DocumentUri, LanguageFeatures.None);

		Assert.IsTrue(host.Coordinator.IsViewAttached(view.DocumentView));

		view.Dispose();

		Assert.IsFalse(host.Coordinator.IsViewAttached(view.DocumentView), "the view detached itself before it was taken apart");

		// An operation of the coordinator after the disposal has no view to acknowledge, and nothing throws.
		DocumentViewCoordinatorUnblockedResult<DocumentRenameResult> renamed = await host.Coordinator.RenameAsync(
			new DocumentRenameRequest(snapshot.Identity, snapshot.OnDiskStamp, folder.PathOf("new.txt")));

		Assert.AreEqual(DocumentRenameOutcome.Renamed, renamed.StoreResult.Outcome);
		Assert.AreEqual(snapshot.DocumentUri, view.DocumentUri, "a disposed view does not follow the rename");
	});

	[TestMethod]
	public void Dispose_AfterTheCoordinatorWasDisposed_DoesNotThrow() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptFolder folder = new();
		ScriptEditorUndoTests.StoreHost host = new();

		DocumentSnapshot snapshot = await OpenFileAsync(host, folder.Write("old.txt", "first"));
		ScriptEditorView view = fixture.CreateDetachedView(new ScriptEditorServices { DocumentIdentity = new() });

		await view.OpenAsync(host.Coordinator, snapshot.DocumentUri, LanguageFeatures.None);
		await host.DisposeAsync();

		view.Dispose();
		view.Dispose();
	});

	[TestMethod]
	public void Attach_TheOtherWay_StillWorksForAViewThatTheStudioOpensThroughTheCoordinatorItself() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptFolder folder = new();
		await using ScriptEditorUndoTests.StoreHost host = new();

		DocumentSnapshot snapshot = await OpenFileAsync(host, folder.Write("script.txt", "first"));
		using ScriptEditorView view = fixture.CreateDetachedView(new ScriptEditorServices { DocumentIdentity = new() });

		view.Attach(snapshot.DocumentUri, LanguageFeatures.None);

		DocumentViewCoordinatorOpenResult result = await host.Coordinator.AttachViewAsync(snapshot.DocumentUri, view.DocumentView);

		Assert.AreEqual(DocumentViewCoordinatorOpenOutcome.Opened, result.Outcome);
		Assert.AreEqual(snapshot.DocumentUri, view.DocumentView.DocumentUri);
		Assert.AreEqual(view.DocumentUri, view.DocumentView.DocumentUri);

		// A rename is followed here as well, whoever attached the view.
		await host.Coordinator.RenameAsync(new DocumentRenameRequest(snapshot.Identity, snapshot.OnDiskStamp, folder.PathOf("moved.txt")));

		Assert.AreEqual(DocumentUri.FromLocalPath(folder.PathOf("moved.txt")), view.DocumentUri);

		host.Coordinator.DetachView(view.DocumentView);
	});
}
