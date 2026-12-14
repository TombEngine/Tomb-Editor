using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Profiles;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// Following the files on disk (plan T47f): a clean document reloads, a document with unsaved text asks what should win (and waits for the main
/// window), <c>.tide</c> is never reported, and the language bindings are told what changed.
/// </summary>
[TestClass]
public class ReloadTests
{
	private const int ReloadFromDisk = 0;
	private const int KeepMine = 1;
	private const int DecideLater = 2;

	// A write that replaces a file leaves it missing for a moment; a test that polls the file reads it again.
	private static string? TryRead(string path)
	{
		try
		{
			return File.ReadAllText(path);
		}
		catch (IOException)
		{
			return null;
		}
	}

	private static async Task<(EditorTab Tab, string Path)> OpenOtherAsync(StudioHarness studio, string text = "other file\r\n")
	{
		string path = Path.Combine(studio.ScriptFolder, "Other.txt");

		await File.WriteAllTextAsync(path, text);

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		return ((await documents.OpenAsync(path))!, path);
	}

	[TestMethod]
	public void TheScriptFolderIsWatched() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		Assert.IsTrue(studio.Services.GetRequiredService<DocumentReloadService>().IsWatching);
	});

	[TestMethod]
	public void AScriptFolderThatIsMissingAtTheStart_IsReportedByTheSupervisorWithItsCode() => WpfTestHost.RunAsync(async () =>
	{
		var capture = new CapturingLoggerProvider();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			configure: services => services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(capture)),
			beforeSteps: harness => Directory.Delete(harness.ScriptFolder, recursive: true));

		var reload = studio.Services.GetRequiredService<DocumentReloadService>();

		Assert.IsFalse(reload.IsWatching);
		Assert.AreEqual(
			1,
			capture.Entries.Count(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("is not watched", StringComparison.Ordinal)),
			"The supervisor names the code once: " + string.Join(" | ", capture.Entries.Where(static entry => entry.Level >= LogLevel.Warning).Select(static entry => entry.Message)));
		Assert.IsTrue(capture.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("RootUnavailable", StringComparison.Ordinal)));
		Assert.IsFalse(capture.Entries.Any(static entry => entry.Message.Contains("could not be watched", StringComparison.Ordinal)), "The same failure is not told a second time.");

		// The folder comes back: the supervisor tries again on its interval and the studio follows it.
		_ = Directory.CreateDirectory(studio.ScriptFolder);

		await WpfTestHost.WaitUntilAsync(() => reload.IsWatching, "the folder that came back is watched", 15000);
	});

	// The file watcher of the Toolkit reports a rename as Renamed only for a file that it knows: one whose creation was dispatched already (FileChangeCoalescer: a file that is created and
	// renamed inside one debounce window is a file created at the new path). A person renames a file long after it was made, so the tests wait for the dispatch that names the file first.
	private static async Task LetTheWatcherKnowTheFileAsync(StudioHarness studio, string path)
	{
		var reload = studio.Services.GetRequiredService<DocumentReloadService>();

		await WpfTestHost.WaitUntilAsync(() => reload.HasDispatched(path), "the creation of the file to be dispatched", 15000);
		await reload.LastPass;
	}

	// A file outside the script folder, which the watcher does not see, so a test that calls the follow itself is the only one that moves the tab.
	private static async Task<(EditorTab Tab, string Path)> OpenUnwatchedAsync(StudioHarness studio, string name, string text)
	{
		string path = Path.Combine(studio.Root, name);

		await File.WriteAllTextAsync(path, text);

		return ((await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(path))!, path);
	}

	private static string[] TitlesOf(DocumentSession documents)
		=> [.. documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(DocumentSession.GetTitle)];

	// Parity recheck P5: WinForms retargeted the tab of a file that another program renamed.
	[TestMethod]
	public void ACleanTab_FollowsAFileThatAnotherProgramRenamed() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		string moved = Path.Combine(studio.ScriptFolder, "Moved.txt");

		await LetTheWatcherKnowTheFileAsync(studio, path);

		File.Move(path, moved);

		await WpfTestHost.WaitUntilAsync(() => TitlesOf(documents).Contains("Moved.txt") && !TitlesOf(documents).Contains("Other.txt"), "the tab to follow the file", 15000);

		EditorTab followed = documents.Layout.FindTab(DocumentUri.FromLocalPath(moved))!;

		Assert.AreEqual("other file\r\n", DocumentSession.GetView(followed)!.Editor.Text);
		Assert.IsFalse(documents.IsModified(followed.DocumentUri));
		Assert.AreEqual(0, messages.Questions.Count);
		Assert.IsNull(documents.Layout.FindTab(tab.DocumentUri), "No tab shows the old path.");
	});

	[TestMethod]
	public void ADirtyTab_FollowsTheRenamedFile_WithItsUnsavedText_StillDirty() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		string moved = Path.Combine(studio.ScriptFolder, "Moved.txt");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");
		await DocumentSession.GetView(tab)!.DocumentView.PublishPendingEditsAsync();

		Assert.IsTrue(documents.IsModified(tab.DocumentUri));

		await LetTheWatcherKnowTheFileAsync(studio, path);

		File.Move(path, moved);

		await WpfTestHost.WaitUntilAsync(() => TitlesOf(documents).Contains("Moved.txt") && !TitlesOf(documents).Contains("Other.txt"), "the tab to follow the file", 15000);

		EditorTab followed = documents.Layout.FindTab(DocumentUri.FromLocalPath(moved))!;

		Assert.AreEqual("typed other file\r\n", DocumentSession.GetView(followed)!.Editor.Text, "The unsaved text came along.");

		await DocumentSession.GetView(followed)!.DocumentView.PublishPendingEditsAsync();

		Assert.IsTrue(documents.IsModified(followed.DocumentUri), "And it is still unsaved.");
		Assert.AreEqual("other file\r\n", File.ReadAllText(moved), "The file holds what it held.");
	});

	[TestMethod]
	public void ADirtyTab_DoesNotFollowAFileThatIsNotTheRenamedOne_AndKeepsItsText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		string other = Path.Combine(studio.ScriptFolder, "Another.txt");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");
		await DocumentSession.GetView(tab)!.DocumentView.PublishPendingEditsAsync();

		// A file of another length stands at the new path: it is not the file that held the text.
		await File.WriteAllTextAsync(other, "something else entirely\r\n");

		Assert.IsFalse(await documents.FollowRenameAsync(path, other));
		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "The tab stays at the old path.");
		Assert.AreEqual("typed other file\r\n", DocumentSession.GetView(tab)!.Editor.Text);
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(other)));
	});

	// Review S1: the new tab opens first, and the old one goes only when the new one is there, so unsaved text survives a file that cannot be opened.
	[TestMethod]
	public void ATabWhoseNewFileCannotBeOpened_StaysWhereItIs_WithItsText_AndTheUserIsTold() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Held.txt", "held\r\n");
		string moved = Path.Combine(studio.Root, "HeldMoved.txt");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");
		await DocumentSession.GetView(tab)!.DocumentView.PublishPendingEditsAsync();

		File.Move(path, moved);

		// The renamed file is the one that the tab held (same length and write time), and another program holds it so that it cannot be read.
		using var hold = new FileStream(moved, FileMode.Open, FileAccess.Read, FileShare.None);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));

		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "The old tab stays.");
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)), "No half-opened tab is left behind.");
		Assert.AreEqual("typed held\r\n", DocumentSession.GetView(tab)!.Editor.Text);
		Assert.IsTrue(documents.IsModified(tab.DocumentUri), "The text is still unsaved.");

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tab");
		StringAssert.Contains(messages.Questions[0].Message, "HeldMoved.txt");

		// Review S-C: the new document did not stay in the store, so the file that is free again can be followed at once.
		hold.Dispose();

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved), "The second follow onto the same path works.");
		Assert.AreEqual("typed held\r\n", DocumentSession.GetView(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)))?.Editor.Text);
	});

	// Review S-D: a preview tab is not replaced by a follow that fails.
	[TestMethod]
	public void APreviewTabWhoseFollowFails_IsStillThere() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Preview.txt");
		string moved = Path.Combine(studio.Root, "PreviewMoved.txt");

		await File.WriteAllTextAsync(path, "preview\r\n");

		EditorTab? tab = await documents.OpenAsync(path, preview: true);

		Assert.IsNotNull(tab);
		Assert.IsTrue(tab.IsPreview);

		File.Move(path, moved);

		using var hold = new FileStream(moved, FileMode.Open, FileAccess.Read, FileShare.None);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "The preview tab is still there.");
	});

	// A follow that waits at the point where the new tabs are open and the old ones are not closed yet: the place that the races of this change are about.
	private sealed class FollowPause
	{
		private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
		private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public Task Reached => _reached.Task;

		public async Task WaitAsync()
		{
			_reached.TrySetResult();

			await _release.Task;
		}

		public void Release()
			=> _release.TrySetResult();
	}

	// Review M-A: what the user types into the old tab after the new one opened and before the old one closes goes along.
	[TestMethod]
	public void TextTypedIntoTheOldTabWhileTheNewOneIsOpen_GoesAlongToTheNewTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Typing.txt", "typing\r\n");
		string moved = Path.Combine(studio.Root, "TypingMoved.txt");
		ScriptEditorView? oldView = DocumentSession.GetView(tab);

		Assert.IsNotNull(oldView);

		documents.FollowCheckpoint = () =>
		{
			oldView.Editor.Document.Insert(0, "typed ");

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));

		EditorTab? followed = documents.Layout.FindTab(DocumentUri.FromLocalPath(moved));

		Assert.IsNotNull(followed);
		Assert.AreEqual("typed typing\r\n", DocumentSession.GetView(followed)?.Editor.Text, "The text typed while the file opened is in the new tab.");
		Assert.IsTrue(documents.IsModified(followed.DocumentUri), "And it is unsaved.");
	});

	// Review S-A: a write of the old path that lands while the new tab is open is caught by the last look, and the follow is undone.
	[TestMethod]
	public void AWriteOfTheOldPathWhileTheNewTabIsOpen_UndoesTheFollow_AndKeepsTheTabTheBookmarksAndTheStore() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var bookmarks = studio.Services.GetRequiredService<IBookmarkStore>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Race.txt", "race\r\n");
		string moved = Path.Combine(studio.Root, "RaceMoved.txt");

		DocumentSession.GetView(tab)?.Editor.Document.Insert(0, "typed ");

		Assert.IsTrue(bookmarks.TrySave(tab.DocumentUri, [1]));

		File.Move(path, moved);

		documents.FollowCheckpoint = () =>
		{
			File.WriteAllText(path, "typed race\r\n");

			return Task.CompletedTask;
		};

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));

		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "The old tab stays.");
		Assert.AreEqual("typed race\r\n", DocumentSession.GetView(tab)?.Editor.Text);
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)));
		Assert.IsFalse(documents.Store.TryGetSnapshot(DocumentUri.FromLocalPath(moved), out _), "The new document is not left in the store.");
		Assert.IsTrue(bookmarks.TryLoad(tab.DocumentUri, out IReadOnlyList<int> lines));
		CollectionAssert.AreEqual(new[] { 1 }, lines.ToArray(), "The bookmarks are back under the old path.");
		Assert.AreEqual(0, messages.Questions.Count, "A write that won is not an error.");
	});

	// Review S-A: every writer of the file of an open document waits for a follow that is running (the gate reports a writer that finds it taken, which the test counts).
	[TestMethod]
	public void EveryWriterThatStartsDuringTheFollow_WaitsForIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Gates.txt", "gates\r\n");
		string moved = Path.Combine(studio.Root, "GatesMoved.txt");
		var pause = new FollowPause();
		var waited = 0;

		documents.RenameGateBusy += (_, _) => waited++;
		documents.FollowCheckpoint = pause.WaitAsync;

		File.Move(path, moved);

		Task<bool> follow = documents.FollowRenameAsync(path, moved);

		await pause.Reached;

		Task<DocumentSessionSaveResult> save = documents.SaveAsync(tab.DocumentUri);
		Task<DocumentSessionSaveResult> format = documents.SaveWithFormatAsync(tab.DocumentUri, DocumentFormats.Utf8WithBom);
		Task<DocumentSessionSaveResult> keepMine = documents.ResolveConflictAsync(tab.DocumentUri, new FileStamp(true, 1, DateTime.UtcNow, null), DocumentConflictResolutionMode.ResolveWithLogical);

		Task<DocumentSessionSaveResult> saveAs = documents.SaveAsAsync(tab.DocumentUri, Path.Combine(studio.Root, "GatesAs.txt"));
		Task<bool> rename = documents.RenameAsync(tab.DocumentUri, Path.Combine(studio.Root, "GatesRenamed.txt"));

		Assert.AreEqual(5, waited, "The save, the save with another format, the answer keep mine, Save As and the rename all wait.");

		pause.Release();

		Assert.IsTrue(await follow);

		// They ran after the follow closed the old document, so none of them could write the old path.
		Assert.AreEqual(DocumentSessionSaveOutcome.NotTracked, (await save).Outcome);
		Assert.AreEqual(DocumentSessionSaveOutcome.NotTracked, (await format).Outcome);
		Assert.AreEqual(DocumentSessionSaveOutcome.NotTracked, (await keepMine).Outcome);
		Assert.AreEqual(DocumentSessionSaveOutcome.NotTracked, (await saveAs).Outcome);
		Assert.IsFalse(await rename);
		Assert.IsFalse(File.Exists(path), "Nothing wrote the old path.");
		Assert.IsFalse(File.Exists(Path.Combine(studio.Root, "GatesAs.txt")), "Nothing wrote the destination of Save As.");
	});

	[TestMethod]
	public void AFollowThatStartsInsideASave_WaitsForTheSave() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Inside.txt", "inside\r\n");
		string moved = Path.Combine(studio.Root, "InsideMoved.txt");
		Task<bool>? follow = null;
		var waited = 0;

		documents.RenameGateBusy += (_, _) => waited++;
		documents.Saving += (_, _) => follow ??= documents.FollowRenameAsync(path, moved);

		File.Move(path, moved);

		_ = await documents.SaveAsync(tab.DocumentUri);

		Assert.AreEqual(1, waited, "The follow found the gate taken by the save.");
		Assert.IsNotNull(follow);
		Assert.IsTrue(await follow);
	});

	// A store of bookmarks in memory whose load of one document waits until the test lets it go: the restore of the new view is then in flight while the follow runs.
	private sealed class GatedBookmarkStore : IBookmarkStore
	{
		private readonly Dictionary<DocumentUri, IReadOnlyList<int>> _lines = [];
		private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
		private readonly TaskCompletionSource _saved = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public DocumentUri? GatedUri { get; set; }

		public Task FirstSave => _saved.Task;

		public void Release()
			=> _gate.TrySetResult();

		public bool TrySave(DocumentUri documentUri, IReadOnlyList<int> bookmarkLineNumbers)
		{
			lock (_lines)
				_lines[documentUri] = bookmarkLineNumbers;

			_saved.TrySetResult();

			return true;
		}

		public bool TryLoad(DocumentUri documentUri, out IReadOnlyList<int> bookmarkLineNumbers)
		{
			lock (_lines)
				return _lines.TryGetValue(documentUri, out bookmarkLineNumbers!) || (bookmarkLineNumbers = []) is { };
		}

		public bool TryRename(DocumentUri oldDocumentUri, DocumentUri newDocumentUri)
		{
			lock (_lines)
			{
				if (_lines.Remove(oldDocumentUri, out IReadOnlyList<int>? lines))
					_lines[newDocumentUri] = lines;
			}

			return true;
		}

		public async Task<BookmarkLoadResult> LoadAsync(DocumentUri documentUri, CancellationToken cancellationToken = default)
		{
			if (documentUri == GatedUri)
				await _gate.Task.ConfigureAwait(false);

			return new BookmarkLoadResult(TryLoad(documentUri, out IReadOnlyList<int> lines), lines);
		}
	}

	// Review S-E, S-3: the bookmarks of a document with unsaved text land on the lines that they have now, not on the lines of the last toggle (a line was inserted above one), and a restore
	// of the new view that is still in flight does not move them. The load of the store is held until the follow is over, so the order is not left to chance.
	[TestMethod]
	public void ADirtyTabsBookmarks_LandOnTheirLinesNow_WhileTheRestoreOfTheNewViewIsStillInFlight() => WpfTestHost.RunAsync(async () =>
	{
		var store = new GatedBookmarkStore();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IBookmarkStore>(store));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Marks.txt", "a\r\nb\r\nc\r\n");
		string moved = Path.Combine(studio.Root, "MarksMoved.txt");
		ScriptEditorView? view = DocumentSession.GetView(tab);

		Assert.IsNotNull(view);

		view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(3).Offset;
		view.ToggleBookmark();
		await store.FirstSave;
		view.Editor.Document.Insert(0, "typed\r\n");

		CollectionAssert.AreEqual(new[] { 4 }, view.BookmarkedLines.ToArray(), "The store holds line 3 (the toggle), the editor line 4.");

		store.GatedUri = DocumentUri.FromLocalPath(moved);
		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));

		ScriptEditorView? followed = DocumentSession.GetView(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)));

		Assert.IsNotNull(followed);
		Assert.AreEqual("typed\r\na\r\nb\r\nc\r\n", followed.Editor.Text);
		CollectionAssert.AreEqual(new[] { 4 }, followed.BookmarkedLines.ToArray(), "The bookmark is on the line that it marked, before the restore of the store ran.");

		store.Release();
		WpfTestHost.Flush();

		CollectionAssert.AreEqual(new[] { 4 }, followed.BookmarkedLines.ToArray(), "The restore that was in flight changes nothing.");
	});

	private static Task<StudioHarness> StartWithALanguageFileAsync()
		=> StudioHarness.StartAsync(seed: studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nOne\r\nTwo\r\n");
		});

	// A file that two tabs of one document show: the string table and the text of the same file, in two groups. The watcher is stopped, so only the test moves the tabs.
	private static async Task<(EditorTab Table, EditorTab Text, string Path, string Moved)> OpenTableAndTextAsync(StudioHarness studio)
	{
		await studio.Services.GetRequiredService<DocumentReloadService>().StopAsync(CancellationToken.None);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "English.txt");
		EditorTab table = await documents.OpenAsync(path) ?? throw new InvalidOperationException("The table did not open.");
		EditorTab text = await documents.OpenAsync(path, editorId: TextStudioEditor.Id) ?? throw new InvalidOperationException("The text did not open.");

		Assert.AreEqual(2, documents.Layout.FindTabs(DocumentUri.FromLocalPath(path)).Count);

		return (table, text, path, Path.Combine(studio.ScriptFolder, "Moved.txt"));
	}

	// Review M-B: text typed into the second view of a document, which has not published it, is in the new document.
	[TestMethod]
	public void TextTypedIntoTheSecondViewOfTheDocument_GoesAlongToTheNewTabs() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartWithALanguageFileAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab table, EditorTab text, string path, string moved) = await OpenTableAndTextAsync(studio);

		documents.FollowCheckpoint = () =>
		{
			DocumentSession.GetView(text)?.Editor.Document.Insert(0, "typed ");

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));

		IReadOnlyList<EditorTab> followed = documents.Layout.FindTabs(DocumentUri.FromLocalPath(moved));

		Assert.AreEqual(2, followed.Count, "Both views of the document followed.");
		Assert.IsNull(documents.Layout.FindTab(table.DocumentUri), "No tab shows the old path.");

		EditorTab? code = followed.FirstOrDefault(static tab => DocumentSession.GetView(tab) is not null);

		Assert.IsNotNull(code);
		Assert.AreEqual("typed [Strings]\r\nOne\r\nTwo\r\n", DocumentSession.GetView(code)?.Editor.Text);
		Assert.IsTrue(documents.IsModified(code.DocumentUri), "And it is unsaved.");
	});

	// Review M-B: a new tab is not shown before the step that closes the old one, so nothing is typed into it.
	[TestMethod]
	public void TheNewTabsAreNotShownWhileTheOldOnesAreTypedInto_AndTheShownTabIsShownAgainAfterTheStep() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartWithALanguageFileAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab table, EditorTab text, string path, string moved) = await OpenTableAndTextAsync(studio);
		var movedUri = DocumentUri.FromLocalPath(moved);
		bool? oldTabWasShown = null;

		documents.Layout.Activate(text);
		documents.FollowCheckpoint = () =>
		{
			oldTabWasShown = ReferenceEquals(documents.Layout.ActiveTab, text) || ReferenceEquals(documents.Layout.ActiveTab, table);

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));
		Assert.AreEqual(true, oldTabWasShown, "While the new tabs were open, an old tab was the shown one.");
		Assert.IsNotNull(documents.Layout.ActiveTab);
		Assert.AreEqual(movedUri, documents.Layout.ActiveTab.DocumentUri);
		Assert.IsNotNull(DocumentSession.GetView(documents.Layout.ActiveTab), "The text tab, which was shown, is shown again.");
	});

	// Review S-2: a tab that the user closes while the new ones open is left out, and the others still follow.
	[TestMethod]
	public void ATabClosedWhileTheNewOnesOpen_IsLeftOut_AndTheOthersStillFollow() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartWithALanguageFileAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab table, EditorTab text, string path, string moved) = await OpenTableAndTextAsync(studio);

		documents.FollowCheckpoint = () =>
		{
			documents.Layout.Remove(table);

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));

		IReadOnlyList<EditorTab> followed = documents.Layout.FindTabs(DocumentUri.FromLocalPath(moved));

		Assert.AreEqual(1, followed.Count, "Only the tab that is still open followed.");
		Assert.IsNotNull(DocumentSession.GetView(followed[0]));
		Assert.IsNull(documents.Layout.FindTab(text.DocumentUri), "The old path has no tab.");
	});

	// Review S-4: a document that was clean when the follow began and was typed into since gets the check of the file as well.
	[TestMethod]
	public void ATabTypedIntoDuringTheOpen_IsNotCarriedOntoAFileThatIsNotTheRenamedOne() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Other.txt", "other\r\n");
		string moved = Path.Combine(studio.Root, "OtherMoved.txt");
		ScriptEditorView? view = DocumentSession.GetView(tab);

		Assert.IsNotNull(view);

		File.Move(path, moved);

		documents.FollowCheckpoint = () =>
		{
			view.Editor.Document.Insert(0, "typed ");
			File.WriteAllText(moved, "a file that somebody else put here\r\n");

			return Task.CompletedTask;
		};

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "The old tab stays with its text.");
		Assert.AreEqual("typed other\r\n", view.Editor.Text);
		Assert.AreEqual("a file that somebody else put here\r\n", File.ReadAllText(moved), "The other file is not overwritten.");
	});

	// Review S2: a save that wrote the old path again after the rename holds the newest text, so the tab stays on it.
	[TestMethod]
	public void ATabWhoseFileWasSavedAgainAfterTheRename_DoesNotMoveOntoTheOlderText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Saved.txt", "saved\r\n");
		string moved = Path.Combine(studio.Root, "SavedMoved.txt");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "newest ");

		File.Move(path, moved);

		// A write of the old path after the rename (what a save or an autosave of a program does; a save of the studio did not write a file that is gone in this
		// harness), so the test makes the write that the guard is about.
		await File.WriteAllTextAsync(path, "newest saved\r\n");

		Assert.IsTrue(File.Exists(path), "The old path holds a file again.");
		Assert.IsFalse(await documents.FollowRenameAsync(path, moved), "The tab holds the newest text, so it stays.");
		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri));
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)));
		Assert.AreEqual("newest saved\r\n", File.ReadAllText(path));
	});

	// Review S3: the tab comes back where it stood, with the caret and the bookmarks it had.
	[TestMethod]
	public void AFollowedTab_KeepsItsPlaceInTheStrip_ItsCaret_AndItsBookmarks() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var bookmarks = studio.Services.GetRequiredService<IBookmarkStore>();
		(_, _) = await OpenUnwatchedAsync(studio, "First.txt", "first\r\n");
		(EditorTab middle, string path) = await OpenUnwatchedAsync(studio, "Middle.txt", "one\r\ntwo\r\nthree\r\n");
		(_, _) = await OpenUnwatchedAsync(studio, "Last.txt", "last\r\n");
		string moved = Path.Combine(studio.Root, "MiddleMoved.txt");
		int index = middle.Group.Tabs.ToList().IndexOf(middle);

		DocumentSession.GetView(middle)!.Editor.CaretOffset = 6;
		Assert.IsTrue(bookmarks.TrySave(middle.DocumentUri, [2]));

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));

		EditorTab followed = documents.Layout.FindTab(DocumentUri.FromLocalPath(moved))!;

		Assert.AreEqual(index, followed.Group.Tabs.ToList().IndexOf(followed), "The tab stands where the old one stood.");
		Assert.AreEqual(6, DocumentSession.GetView(followed)!.Editor.CaretOffset, "The caret is where it was.");
		Assert.IsTrue(bookmarks.TryLoad(followed.DocumentUri, out IReadOnlyList<int> lines));
		CollectionAssert.AreEqual(new[] { 2 }, lines.ToArray(), "The bookmarks went with the file.");
	});

	// Review S4: a rename onto a file that is open (a program that saves through a temporary file) reloads that file, and no tab is added or lost.
	[TestMethod]
	public void ARenameOntoAnOpenFile_ReloadsIt_AndLeavesOneTabForIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		string temporary = Path.Combine(studio.ScriptFolder, "Other.tmp");

		await LetTheWatcherKnowTheFileAsync(studio, path);

		await File.WriteAllTextAsync(temporary, "saved through a temporary file\r\n");
		await LetTheWatcherKnowTheFileAsync(studio, temporary);

		File.Move(temporary, path, overwrite: true);

		await WpfTestHost.WaitUntilAsync(() => DocumentSession.GetView(tab)!.Editor.Text == "saved through a temporary file\r\n", "the open file to reload", 15000);

		CollectionAssert.AreEqual(new[] { "Other.txt" }, TitlesOf(documents).Where(static title => title.StartsWith("Other", StringComparison.Ordinal)).ToArray());
	});

	[TestMethod]
	public void AFollowOntoAFileThatIsOpenInAnotherTab_MovesNothing_AndLosesNoText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab first, string firstPath) = await OpenUnwatchedAsync(studio, "OntoFirst.txt", "first\r\n");
		(EditorTab second, string secondPath) = await OpenUnwatchedAsync(studio, "OntoSecond.txt", "second\r\n");

		DocumentSession.GetView(first)!.Editor.Document.Insert(0, "typed ");

		File.Move(firstPath, secondPath, overwrite: true);

		Assert.IsFalse(await documents.FollowRenameAsync(firstPath, secondPath));
		Assert.AreEqual(1, documents.Layout.FindTabs(second.DocumentUri).Count, "No second tab for the file that was replaced.");
		Assert.IsNotNull(documents.Layout.FindTab(first.DocumentUri));
		Assert.AreEqual("typed first\r\n", DocumentSession.GetView(first)!.Editor.Text, "The text of the tab that held the file stays in it.");
	});

	[TestMethod]
	public void ADeleteAndACreate_StillLeaveTheTabAtItsOldPath() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		string created = Path.Combine(studio.ScriptFolder, "Created.txt");

		File.Delete(path);

		await Task.Delay(1200);
		await File.WriteAllTextAsync(created, "a new file\r\n");
		await studio.Services.GetRequiredService<DocumentReloadService>().LastPass;
		await Task.Delay(1500);

		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "Two events that are no rename move nothing.");
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(created)));
	});

	[TestMethod]
	public void ACleanDocument_ReloadsWhenItsFileChangesOnDisk() => WpfTestHost.RunAsync(async () =>
	{
		// A question would fail the test: a document with no unsaved text reloads without asking.
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		var view = DocumentSession.GetView(tab)!;

		await File.WriteAllTextAsync(path, "written by another program\r\n");

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == "written by another program\r\n", "the editor follows the file");

		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual(0, messages.Questions.Count);
	});

	[TestMethod]
	public void ADirtyDocumentWhoseFileChanged_Asks_AndReloadFromDiskDropsTheText() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(ReloadFromDisk);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		var view = DocumentSession.GetView(tab)!;
		var dropped = new List<DocumentDroppedEventArgs>();

		documents.TextDropped += (_, e) => dropped.Add(e);
		view.Editor.Document.Insert(0, "mine ");

		await File.WriteAllTextAsync(path, "disk wins\r\n");

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the question about the changed file");

		StringAssert.Contains(messages.Questions[0].Message, "Other.txt");
		CollectionAssert.AreEqual(new[] { "Reload from disk", "Keep my version", "Decide later" }, messages.Questions[0].CustomButtons!.ToArray());

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == "disk wins\r\n", "the file is reloaded");

		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual("disk wins\r\n", File.ReadAllText(path));

		await WpfTestHost.WaitUntilAsync(() => dropped.Count == 1, "the dropped text is announced, so its draft is deleted");
	});

	[TestMethod]
	public void KeepMyVersion_OverwritesTheFileWithTheUnsavedText() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(KeepMine);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);
		var saved = new List<DocumentSavedEventArgs>();

		documents.Saved += (_, e) => saved.Add(e);

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "mine ");

		await File.WriteAllTextAsync(path, "disk text\r\n");

		await WpfTestHost.WaitUntilAsync(() => TryRead(path) == "mine other file\r\n", "the file holds the unsaved text");
		await WpfTestHost.WaitUntilAsync(() => !documents.IsModified(tab.DocumentUri), "the document is saved");
		await WpfTestHost.WaitUntilAsync(() => saved.Count == 1, "the save is announced");

		Assert.AreEqual(DocumentSaveOrigin.User, saved.Single().Origin, "The user chose to keep their text: that is a save of the user.");
	});

	[TestMethod]
	public void DecideLater_ChangesNothing_AndASaveMeetsTheConflict() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(DecideLater);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "mine ");

		await File.WriteAllTextAsync(path, "disk text\r\n");

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the question about the changed file");

		// The answer is Decide later: the pass ends with nothing changed (its end is the signal, not a delay).
		await studio.Services.GetRequiredService<DocumentReloadService>().LastPass.WaitAsync(TimeSpan.FromSeconds(30));

		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual("disk text\r\n", File.ReadAllText(path));
		Assert.AreEqual("mine other file\r\n", DocumentSession.GetView(tab)!.Editor.Text);
		Assert.AreEqual(DocumentSessionSaveOutcome.Conflict, (await documents.SaveAsync(tab.DocumentUri)).Outcome);
	});

	[TestMethod]
	public void TheQuestionWaitsUntilTheMainWindowIsInTheForeground() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(ReloadFromDisk);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var scope = studio.Services.GetRequiredService<ProjectScope>();
		var reload = studio.Services.GetRequiredService<DocumentReloadService>();
		(EditorTab tab, string path) = await OpenOtherAsync(studio);

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "mine ");

		// The user works in another program: TombIDE is not in the foreground.
		scope.NotifyMainWindowFocusChanged(false);

		await File.WriteAllTextAsync(path, "changed meanwhile\r\n");

		// The pass found the conflict and waits for the window: only now does "no question yet" say something.
		await WpfTestHost.WaitUntilAsync(() => reload.QuestionsWaitingForTheMainWindow == 1, "the conflict waits for the main window");

		Assert.AreEqual(0, messages.Questions.Count, "No question opens over another program.");

		scope.NotifyMainWindowFocusChanged(true);

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the question after the window came back");
	});

	[TestMethod]
	public void TheStateFolderIsNeverReported_AndOtherFilesAre() => WpfTestHost.RunAsync(async () =>
	{
		var listener = new RecordingListener();

		// The script folder is the project folder, so .tide lies below the watched folder.
		await using StudioHarness studio = await StudioHarness.StartAsync(
			configure: services => services.AddSingleton<IProjectFilesListener>(listener),
			scriptFolderIsRoot: true);

		string stateFile = Path.Combine(studio.Root, ".tide", "state", "probe.json");

		Directory.CreateDirectory(Path.GetDirectoryName(stateFile)!);
		await File.WriteAllTextAsync(stateFile, "{}");

		string other = Path.Combine(studio.Root, "FromAnotherProgram.txt");

		await File.WriteAllTextAsync(other, "text");

		await WpfTestHost.WaitUntilAsync(() => listener.Paths.Any(path => path.EndsWith("FromAnotherProgram.txt", StringComparison.OrdinalIgnoreCase)), "the new file is reported");

		Assert.IsFalse(listener.Paths.Any(static path => path.Contains(".tide", StringComparison.OrdinalIgnoreCase)), "The state folder is never reported (T46).");
	});

	[TestMethod]
	public void AChangedFileIsReportedToTheIrisScriptBindingsOfTheOpenEditors() => WpfTestHost.RunAsync(async () =>
	{
		// The binding of the project serves its open editor; it is told once, whatever the number of its editors.
		var binding = new RecordingBinding();
		var module = new Languages.FakeLanguageModule("irisScript", features: () => new LanguageFeatures { DocumentSynchronization = binding });

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => Languages.LanguageModuleTests.ServeModules(services, Infrastructure.TestProfiles.IrisScriptAndLua, module));

		string plugin = Path.Combine(studio.ScriptFolder, "Plugin_Demo.script");

		await File.WriteAllTextAsync(plugin, "<START_CONSTANTS>\r\n<END>\r\n");

		await WpfTestHost.WaitUntilAsync(() => binding.Paths.Any(path => path.EndsWith("Plugin_Demo.script", StringComparison.OrdinalIgnoreCase)), "the binding is told about the file");
	});

	[TestMethod]
	public void AFileListedInTheScriptByAnotherProgram_ChangesTheTokensOfTheOpenDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var workspace = studio.Services.GetRequiredService<ScriptWorkspace>();

		// A file with no section: read as a script, its lines are unknown commands; read as a language file (the script lists it), they are text.
		const string frenchText = "; note\r\nHello world\r\nSecond = line\r\nName= x\r\n";
		string frenchPath = Path.Combine(studio.ScriptFolder, "French.txt");

		await File.WriteAllTextAsync(frenchPath, frenchText);

		// The real IrisScript module of the project serves the editor of the file.
		EditorTab tab = (await documents.OpenAsync(frenchPath))!;
		DocumentUri uri = tab.DocumentUri;
		LanguageFeatures features = DocumentSession.GetView(tab)!.Features!;

		var tokens = new List<IReadOnlyList<SemanticToken>>();

		features.SemanticTokens!.SemanticTokensChanged += (_, e) =>
		{
			if (e.DocumentUri == uri)
				tokens.Add(e.Tokens);
		};

		static bool HasUnknownWords(IReadOnlyList<SemanticToken> list)
			=> list.Any(static token => token.Type is "unknownCommand" or "unknownName");

		// The file is not listed in the script yet, so the studio does not sync it; the test reports its text itself.
		features.DocumentSynchronization!.UpdateDocument(uri, frenchText, 1);

		await WpfTestHost.WaitUntilAsync(() => tokens.Count > 0 && HasUnknownWords(tokens[^1]), "the file is read as a script: unknown words");

		// Another program lists the file in the script; the watcher tells the binding, and the tokens of the open document follow.
		await File.WriteAllTextAsync(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\nFile= 1,French.txt\r\n");

		await WpfTestHost.WaitUntilAsync(() => tokens.Count > 0 && !HasUnknownWords(tokens[^1]), "the tokens follow the changed script", 20000);
	});

	private sealed class NoDocuments : IDocumentSnapshotSource
	{
		public Task<Nickelony.CodeKit.Text.ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
			=> Task.FromResult<Nickelony.CodeKit.Text.ITextSnapshot?>(null);
	}

	private sealed class RecordingListener : IProjectFilesListener
	{
		public List<string> Paths { get; } = [];

		public void OnFilesChanged(IReadOnlyList<string> paths)
			=> Paths.AddRange(paths);
	}

	private sealed class RecordingBinding : IDocumentSynchronizationTarget, IIrisScriptProjectNotifications
	{
		public List<string> Paths { get; } = [];

		public void NotifyFilesChanged(IEnumerable<string> paths)
			=> Paths.AddRange(paths);

		public void OpenDocument(DocumentUri documentUri, string documentText, long? documentVersion = null) { }

		public void UpdateDocument(DocumentUri documentUri, string documentText, long? documentVersion = null) { }

		public void RenameDocument(DocumentUri oldDocumentUri, DocumentUri newDocumentUri, string documentText, long? documentVersion = null) { }

		public void CloseDocument(DocumentUri documentUri) { }

		public void MarkDocumentSaved(DocumentUri documentUri) { }
	}
}
