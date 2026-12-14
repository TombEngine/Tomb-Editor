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
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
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

	// Owner decision, 2026-12-13 (review 4): a document with unsaved text is not followed, so nothing that the user typed moves between two sets of views. The old tab keeps its text, undo
	// history, caret and bookmarks, and the user is told that saving writes to the old path.
	[TestMethod]
	public void ADirtyTab_IsNotFollowed_KeepsItsTextUndoAndBookmarks_AndTheUserIsTold() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Dirty.txt", "one\r\ntwo\r\n");
		string moved = Path.Combine(studio.Root, "DirtyMoved.txt");
		ScriptEditorView view = DocumentSession.GetView(tab)!;

		view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(2).Offset;
		view.ToggleBookmark();
		view.Editor.Document.Insert(0, "typed ");
		view.Editor.CaretOffset = 3;
		await view.DocumentView.PublishPendingEditsAsync();

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));

		Assert.AreSame(tab, documents.Layout.FindTab(tab.DocumentUri), "The old tab stays.");
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)), "No tab shows the new path.");
		Assert.AreEqual("typed one\r\ntwo\r\n", view.Editor.Text);
		Assert.AreEqual(3, view.Editor.CaretOffset);
		Assert.IsTrue(view.Editor.Document.UndoStack.CanUndo, "The undo history is the one it was.");
		CollectionAssert.AreEqual(new[] { 2 }, view.BookmarkedLines.ToArray());
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tab");
		StringAssert.Contains(messages.Questions[0].Message, "Dirty.txt");
		StringAssert.Contains(messages.Questions[0].Message, "DirtyMoved.txt");

		// Review 5 S-2: saving writes the old path, as the message says; a file that is gone has nothing to conflict with, so no question comes first.
		Assert.AreEqual(DocumentSessionSaveOutcome.Saved, (await documents.SaveAsync(tab.DocumentUri)).Outcome);
		Assert.AreEqual("typed one\r\ntwo\r\n", File.ReadAllText(path));
		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
	});

	// Review S1: the new tab opens first, and the old one goes only when the new one is there, so unsaved text survives a file that cannot be opened.
	[TestMethod]
	public void ATabWhoseNewFileCannotBeOpened_StaysWhereItIs_AndTheUserIsTold() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Held.txt", "held\r\n");
		string moved = Path.Combine(studio.Root, "HeldMoved.txt");

		File.Move(path, moved);

		// The renamed file is the one that the tab held (same length and write time), and another program holds it so that it cannot be read.
		using var hold = new FileStream(moved, FileMode.Open, FileAccess.Read, FileShare.None);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));

		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "The old tab stays.");
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)), "No half-opened tab is left behind.");
		Assert.AreEqual("held\r\n", DocumentSession.GetView(tab)!.Editor.Text);
		Assert.IsFalse(documents.IsModified(tab.DocumentUri));

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tab");
		StringAssert.Contains(messages.Questions[0].Message, "HeldMoved.txt");

		// Review S-C: the new document did not stay in the store, so the file that is free again can be followed at once.
		hold.Dispose();

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved), "The second follow onto the same path works.");
		Assert.AreEqual("held\r\n", DocumentSession.GetView(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)))?.Editor.Text);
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

	// Review M-A, owner decision 2026-12-13: what the user types into the old tab after the follow began stops the follow. Nothing moves, the old tab keeps the text, and the user is told.
	[TestMethod]
	public void TextTypedIntoTheOldTabWhileTheNewOneIsOpen_StopsTheFollow_AndStaysInTheOldTab() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Typing.txt", "typing\r\n");
		string moved = Path.Combine(studio.Root, "TypingMoved.txt");
		var movedUri = DocumentUri.FromLocalPath(moved);
		ScriptEditorView oldView = DocumentSession.GetView(tab)!;

		documents.FollowCheckpoint = () =>
		{
			oldView.Editor.Document.Insert(0, "typed ");

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));

		Assert.AreSame(tab, documents.Layout.FindTab(tab.DocumentUri));
		Assert.AreEqual("typed typing\r\n", oldView.Editor.Text, "The text is where it was typed.");
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.IsNull(documents.Layout.FindTab(movedUri), "The new tab, which held only the text of the file, is closed.");
		Assert.IsFalse(documents.Store.TryGetSnapshot(movedUri, out _), "And its document is gone from the store.");

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tab");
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

		Assert.IsTrue(bookmarks.TrySave(tab.DocumentUri, [1]));

		File.Move(path, moved);

		documents.FollowCheckpoint = () =>
		{
			File.WriteAllText(path, "typed race\r\n");

			return Task.CompletedTask;
		};

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));

		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "The old tab stays.");
		Assert.AreEqual("race\r\n", DocumentSession.GetView(tab)?.Editor.Text);
		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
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

	// Review S-4: every group shows again the tab that it showed, not only the group that had the focus.
	[TestMethod]
	public void EveryGroupShowsTheFollowedTabThatItShowed_AndTheActiveGroupKeepsTheFocus() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab first, _) = await OpenUnwatchedAsync(studio, "GroupOne.txt", "one\r\n");
		(EditorTab other, _) = await OpenUnwatchedAsync(studio, "GroupOther.txt", "other\r\n");
		(EditorTab target, string path) = await OpenUnwatchedAsync(studio, "GroupTarget.txt", "target\r\n");
		string moved = Path.Combine(studio.Root, "GroupMoved.txt");

		// The second group holds the other file and the target, and shows the target; the first group has the focus.
		EditorGroup second = documents.Layout.MoveToNewGroup(other, first.Group!, EditorSplitDirection.Right);

		documents.Layout.Move(target, second);
		documents.Layout.Activate(first);

		Assert.AreSame(target, second.ActiveTab, "The second group shows the target.");
		Assert.AreSame(first, documents.Layout.ActiveTab);

		var movedUri = DocumentUri.FromLocalPath(moved);
		bool? oldTabWasShown = null;

		documents.FollowCheckpoint = () =>
		{
			oldTabWasShown = ReferenceEquals(second.ActiveTab, target) && ReferenceEquals(documents.Layout.ActiveTab, first);

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));
		Assert.AreEqual(true, oldTabWasShown, "While the new tab was open, the old tab was the shown one, and the first group had the focus.");

		EditorTab followed = documents.Layout.FindTab(movedUri)!;

		Assert.AreSame(second, followed.Group);
		Assert.AreSame(followed, second.ActiveTab, "The second group shows the followed tab.");
		Assert.AreSame(first, documents.Layout.ActiveTab, "The focus stays in the first group.");
	});

	// Owner decision, 2026-12-13: the three ways in which a new tab can be shown before the step (a click on its header, an open of the new path from the explorer or the quick open, and the close
	// of the old tab, after which the group falls back to the twin), with text typed into it. A tab whose document the user edited is never closed, and nothing typed is lost.
	[TestMethod]
	public void ANewTabThatIsShownByItsHeader_AndTypedInto_KeepsTheText_WhenTheFollowFinishes() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Header.txt", "header\r\n");
		string moved = Path.Combine(studio.Root, "HeaderMoved.txt");
		var movedUri = DocumentUri.FromLocalPath(moved);

		documents.FollowCheckpoint = () =>
		{
			EditorTab twin = documents.Layout.FindTab(movedUri)!;

			documents.Layout.Activate(twin);
			DocumentSession.GetView(twin)!.Editor.Document.Insert(0, "new ");
			DocumentSession.GetView(twin)!.Editor.CaretOffset = 3;

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved), "The old tab was clean, so the follow finishes.");
		Assert.AreEqual(3, DocumentSession.GetView(documents.Layout.FindTab(movedUri))!.Editor.CaretOffset, "The caret of the twin that the user typed into is not replaced by the one of the old tab.");
		Assert.IsNull(documents.Layout.FindTab(tab.DocumentUri));
		Assert.AreEqual("new header\r\n", DocumentSession.GetView(documents.Layout.FindTab(movedUri))!.Editor.Text);
		Assert.IsTrue(documents.IsModified(movedUri), "And the edit is unsaved.");
	});

	[TestMethod]
	public void ANewPathThatIsOpenedFromTheExplorerDuringTheFollow_ShowsOneTab_AndKeepsWhatIsTypedInto() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Explorer.txt", "explorer\r\n");
		string moved = Path.Combine(studio.Root, "ExplorerMoved.txt");
		var movedUri = DocumentUri.FromLocalPath(moved);
		EditorTab? shown = null;

		documents.FollowCheckpoint = async () =>
		{
			shown = await documents.OpenAsync(moved);
			DocumentSession.GetView(shown)!.Editor.Document.Insert(0, "new ");
		};

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));
		Assert.IsNotNull(shown);
		Assert.AreEqual(1, documents.Layout.FindTabs(movedUri).Count, "One tab shows the new path.");
		Assert.AreSame(shown, documents.Layout.FindTab(movedUri), "It is the tab that the user typed into.");
		Assert.AreEqual("new explorer\r\n", DocumentSession.GetView(shown)!.Editor.Text);
		Assert.IsNull(documents.Layout.FindTab(tab.DocumentUri));
	});

	[TestMethod]
	public void TheOldTabThatIsClosedDuringTheFollow_LeavesTheTwinThatIsTypedInto_Open() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Closed.txt", "closed\r\n");
		string moved = Path.Combine(studio.Root, "ClosedMoved.txt");
		var movedUri = DocumentUri.FromLocalPath(moved);

		documents.FollowCheckpoint = () =>
		{
			documents.Layout.Remove(tab);

			EditorTab twin = documents.Layout.FindTab(movedUri)!;

			// The group shows the twin now (the user closed the old tab and went on to the neighbor).
			documents.Layout.Activate(twin);
			DocumentSession.GetView(twin)!.Editor.Document.Insert(0, "new ");

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved), "No old tab is left to move.");
		Assert.AreEqual("new closed\r\n", DocumentSession.GetView(documents.Layout.FindTab(movedUri))?.Editor.Text, "The twin stays open with the text that was typed.");
		Assert.IsTrue(documents.IsModified(movedUri));
	});

	[TestMethod]
	public void TextTypedIntoTheOldTabAndTheNewTab_IsKeptInBoth_WhenTheFollowStops() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var bookmarks = studio.Services.GetRequiredService<IBookmarkStore>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Both.txt", "both\r\n");
		string moved = Path.Combine(studio.Root, "BothMoved.txt");
		var movedUri = DocumentUri.FromLocalPath(moved);

		Assert.IsTrue(bookmarks.TrySave(tab.DocumentUri, [1]));

		documents.FollowCheckpoint = () =>
		{
			documents.Layout.Activate(documents.Layout.FindTab(movedUri)!);
			DocumentSession.GetView(documents.Layout.FindTab(movedUri))!.Editor.Document.Insert(0, "new ");
			DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "old ");

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
		Assert.AreEqual("old both\r\n", DocumentSession.GetView(tab)!.Editor.Text);
		Assert.AreEqual("new both\r\n", DocumentSession.GetView(documents.Layout.FindTab(movedUri))?.Editor.Text, "The new tab was edited, so it is a document of its own and stays.");
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.IsTrue(documents.IsModified(movedUri));

		// Review 5 S-4: the stored bookmarks of the old document are under its own path again.
		Assert.IsTrue(bookmarks.TryLoad(tab.DocumentUri, out IReadOnlyList<int> lines));
		CollectionAssert.AreEqual(new[] { 1 }, lines.ToArray());
	});

	// Review S-2: a new file that is gone again when the step looks at it ends the follow quietly, and the next follow works.
	[TestMethod]
	public void ANewFileThatVanishesDuringTheFollow_EndsItWithoutAnException_AndTheNextFollowWorks() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Vanish.txt", "vanish\r\n");
		(EditorTab next, string nextPath) = await OpenUnwatchedAsync(studio, "Next.txt", "next\r\n");
		string moved = Path.Combine(studio.Root, "VanishMoved.txt");
		string nextMoved = Path.Combine(studio.Root, "NextMoved.txt");

		documents.FollowCheckpoint = () =>
		{
			File.Delete(moved);

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
		Assert.AreSame(tab, documents.Layout.FindTab(tab.DocumentUri), "The old tab stays, as for a deleted file.");
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)));

		documents.FollowCheckpoint = null;
		File.Move(nextPath, nextMoved);

		Assert.IsTrue(await documents.FollowRenameAsync(nextPath, nextMoved));
		Assert.IsNull(documents.Layout.FindTab(next.DocumentUri));
	});

	// A string table in a window that is not active, so no element has the keyboard focus, as when another application is in front.
	private sealed class ShownTable : IDisposable
	{
		private readonly Window _window;

		public ShownTable(StringTableEditor designer)
		{
			Designer = designer;
			_window = new Window { Content = designer.Element, Width = 640, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			_window.Show();
			WpfTestHost.Flush();
			_window.UpdateLayout();

			Grid = (DataGrid)((FrameworkElement)designer.Element).FindName("RowsGrid");
			Row = Grid.Items[1];
		}

		public StringTableEditor Designer { get; }

		public DataGrid Grid { get; }

		public object Row { get; }

		// The text cell of the second row goes into edit mode, and its box gets the text. The binding commits when the box loses the focus, which it does not do here.
		public TextBox BeginEdit(string text)
		{
			Grid.CurrentCell = new DataGridCellInfo(Row, Grid.Columns[^1]);

			Assert.IsTrue(Grid.BeginEdit(), "The cell is in edit mode.");
			WpfTestHost.Flush();

			var box = (TextBox)Grid.CurrentColumn.GetCellContent(Row);

			box.Text = text;

			return box;
		}

		public bool IsEditing
			=> Grid.CurrentColumn.GetCellContent(Row) is TextBox;

		public void Dispose()
		{
			_window.Content = null;
			_window.Close();
		}
	}

	private static async Task<(StudioHarness Studio, DocumentSession Documents, EditorTab Table, StringTableEditor Designer, string Path, string Moved)> StartWithOpenTableAsync(IMessageBoxService messages)
	{
		StudioHarness studio = await StartWithTableAsync(messages);

		await studio.Services.GetRequiredService<DocumentReloadService>().StopAsync(CancellationToken.None);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "English.txt");
		EditorTab table = (await documents.OpenAsync(path))!;

		return (studio, documents, table, (StringTableEditor)DocumentSession.EditorOf(table)!, path, Path.Combine(studio.ScriptFolder, "Moved.txt"));
	}

	// Review 5 M-1, review 6 S-2: a cell that is still being edited, with no keyboard focus (another application is in front), holds text that the checks do not see until it is committed. The
	// follow commits it, so the file is dirty and is not followed, and the text is kept. The commit leaves the cell open, so the user goes on typing in it.
	[TestMethod]
	public void ACellThatIsStillBeingEdited_IsCommitted_SoTheFileIsNotFollowed_AndTheTextIsKept() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);
		(StudioHarness studio, DocumentSession documents, EditorTab table, StringTableEditor designer, string path, string moved) = await StartWithOpenTableAsync(messages);

		await using (studio)
		{
			using var shown = new ShownTable(designer);
			_ = shown.BeginEdit("Typed in the cell");

			Assert.AreEqual("Two", designer.ViewModel.Sections[0].Rows[1].Text, "The binding commits when the box loses the focus, so the row does not have the text.");
			Assert.IsTrue(designer.HasPendingEdits, "An open edit counts as unsaved.");

			File.Move(path, moved);

			Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
			Assert.AreSame(table, documents.Layout.FindTab(table.DocumentUri), "The designer tab stays.");
			Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)));
			Assert.AreEqual("Typed in the cell", designer.ViewModel.Sections[0].Rows[1].Text, "The text of the cell is in the row.");
			Assert.IsTrue(documents.IsModified(table.DocumentUri), "And the document has it, unsaved.");

			// Review 6 S-2: the cell is still open, so the next key goes into the box and does not replace the cell.
			Assert.IsTrue(shown.IsEditing, "The commit did not close the cell.");

			var current = (TextBox)shown.Grid.CurrentColumn.GetCellContent(shown.Row);

			Assert.AreEqual("Typed in the cell", current.Text, "The box holds what was typed.");

			current.Text = "Typed in the cell, and on";

			Assert.IsTrue(shown.Grid.CommitEdit(DataGridEditingUnit.Cell, true));
			Assert.AreEqual("Typed in the cell, and on", designer.ViewModel.Sections[0].Rows[1].Text);

			await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tab");
		}
	});

	// Review 6 S-1: the open edit counts as unsaved by itself (the editor half), when it opens after the last hand-over, where no commit runs again.
	[TestMethod]
	public void ACellThatOpensAfterTheLastHandOver_StopsTheFollow_AndKeepsItsText() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);
		(StudioHarness studio, DocumentSession documents, EditorTab table, StringTableEditor designer, string path, string moved) = await StartWithOpenTableAsync(messages);

		await using (studio)
		{
			using var shown = new ShownTable(designer);
			TextBox? box = null;

			documents.BeforeFollowStep = () =>
			{
				box = shown.BeginEdit("Typed at the seam");

				return Task.CompletedTask;
			};

			File.Move(path, moved);

			Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
			Assert.IsNotNull(box);
			Assert.AreSame(table, documents.Layout.FindTab(table.DocumentUri));
			Assert.IsTrue(shown.IsEditing);
			Assert.AreEqual("Typed at the seam", box.Text, "The text is still in the box.");

			await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tab");
		}
	});

	// Review 6 S-1: a cell that opens between the first and the last hand-over is committed by the last one.
	[TestMethod]
	public void ACellThatOpensAtTheCheckpoint_IsCommittedByTheLastHandOver() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);
		(StudioHarness studio, DocumentSession documents, EditorTab table, StringTableEditor designer, string path, string moved) = await StartWithOpenTableAsync(messages);

		await using (studio)
		{
			using var shown = new ShownTable(designer);

			documents.FollowCheckpoint = () =>
			{
				_ = shown.BeginEdit("Typed at the checkpoint");

				return Task.CompletedTask;
			};

			File.Move(path, moved);

			Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
			Assert.AreSame(table, documents.Layout.FindTab(table.DocumentUri));
			Assert.AreEqual("Typed at the checkpoint", designer.ViewModel.Sections[0].Rows[1].Text, "The last hand-over committed the cell.");
			Assert.IsTrue(documents.IsModified(table.DocumentUri));

			await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tab");
		}
	});

	// Review 6 S-5: an open cell is unsaved work for the close question, Save All and the exit, and Save writes it.
	[TestMethod]
	public void ACellThatIsStillBeingEdited_IsAskedAboutAtClose_AndSavedWhenTheUserSaysYes() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);
		(StudioHarness studio, DocumentSession documents, EditorTab table, StringTableEditor designer, string path, _) = await StartWithOpenTableAsync(messages);

		await using (studio)
		{
			using var shown = new ShownTable(designer);

			_ = shown.BeginEdit("Typed in the cell");

			CollectionAssert.Contains(documents.GetModifiedDocuments().ToList(), table.DocumentUri, "Save All and the exit see the open cell.");

			EditorTabCloseResult result = await documents.Closer.CloseAsync([table]);

			Assert.AreEqual(1, messages.Questions.Count, "The close asks about the text of the cell.");
			Assert.AreEqual(EditorTabCloseOutcome.Closed, result.Outcome);
			StringAssert.Contains(File.ReadAllText(path), "Typed in the cell", "The save wrote the text of the cell.");
		}
	});

	[TestMethod]
	public void SaveWritesTheTextOfACellThatIsStillBeingEdited() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab table, StringTableEditor designer, string path, _) = await StartWithOpenTableAsync(new ScriptedMessageBox());

		await using (studio)
		{
			using var shown = new ShownTable(designer);

			_ = shown.BeginEdit("Typed in the cell");

			Assert.AreEqual(DocumentSessionSaveOutcome.Saved, (await documents.SaveAsync(table.DocumentUri)).Outcome);
			StringAssert.Contains(File.ReadAllText(path), "Typed in the cell");
		}
	});

	private static Task<StudioHarness> StartWithTableAsync(IMessageBoxService messages)
		=> StudioHarness.StartAsync(
			configure: services => services.AddSingleton(messages),
			seed: studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nOne\r\nTwo\r\n");
			});

	// Review 5 S-1: a character that lands after the last hand-over, which nothing has published, is seen by the step (the seam sits between the last hand-over and the step, and its
	// continuation is synchronous, so the debounce cannot publish the character first).
	[TestMethod]
	public void ACharacterTypedAfterTheLastHandOver_StopsTheFollow_AndIsKept() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Late.txt", "late\r\n");
		string moved = Path.Combine(studio.Root, "LateMoved.txt");
		var movedUri = DocumentUri.FromLocalPath(moved);
		ScriptEditorView view = DocumentSession.GetView(tab)!;

		documents.BeforeFollowStep = () =>
		{
			view.Editor.Document.Insert(0, "x");

			return Task.CompletedTask;
		};

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
		Assert.AreSame(tab, documents.Layout.FindTab(tab.DocumentUri), "The old tab stays.");
		Assert.AreEqual("xlate\r\n", view.Editor.Text, "The character is kept.");
		Assert.IsTrue(view.DocumentView.HasPendingEdits, "It was not in the store when the step looked.");
		Assert.IsNull(documents.Layout.FindTab(movedUri));
		Assert.IsFalse(documents.Store.TryGetSnapshot(movedUri, out _));

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tab");
	});

	// Review 5 S-3: a follow that stops because a view could not hand its text over is told to the user, as the other stops of a tab that holds text are. Two views of one document: the text of
	// the first one overlaps what the second one published, so the first one holds its text back (a conflict of the views) and the hand-over of the document is blocked.
	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public void AViewThatCannotHandItsTextOver_StopsTheFollow_AndTheUserIsTold(bool atTheCheckpoint) => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK, MessageBoxOutcome.OK);
		var capture = new CapturingLoggerProvider();

		messages.EnqueueChoice(DecideLater, DecideLater);

		await using StudioHarness studio = await StudioHarness.StartAsync(
			configure: services =>
			{
				services.AddSingleton<IMessageBoxService>(messages);
				services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(capture));
			});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab first, string path) = await OpenUnwatchedAsync(studio, "Blocked.txt", "blocked\r\n");
		string moved = Path.Combine(studio.Root, "BlockedMoved.txt");
		EditorGroup original = first.Group!;

		_ = documents.Layout.MoveToNewGroup(first, original, EditorSplitDirection.Right);

		EditorTab second = (await documents.OpenAsync(path, original))!;
		ScriptEditorView firstView = DocumentSession.GetView(first)!;
		ScriptEditorView secondView = DocumentSession.GetView(second)!;

		async Task MakeTheConflictAsync()
		{
			firstView.Editor.Document.Insert(0, "A");
			secondView.Editor.Document.Insert(0, "B");
			await secondView.DocumentView.PublishPendingEditsAsync();
			WpfTestHost.Flush();

			Assert.IsTrue(firstView.DocumentView.HasConflict, "The first view holds its text back.");
		}

		// Before the follow, the first hand-over is blocked; at the checkpoint, the last one is.
		if (atTheCheckpoint)
			documents.FollowCheckpoint = MakeTheConflictAsync;
		else
			await MakeTheConflictAsync();

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
		Assert.IsTrue(capture.Entries.Any(static entry => entry.Message.Contains("could not hand their text over", StringComparison.Ordinal)), "The stop is the one that this test is about.");
		Assert.IsTrue(firstView.Editor.Text.StartsWith('A'), "The text of the first view is kept.");
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)));

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Any(static question => question.Message.Contains("BlockedMoved.txt", StringComparison.Ordinal)), "the message about the tabs");
	});

	// Review 5 S-5: a tab of the old document that opens while the new ones do (View Code on a designer) closes with the others when nothing is unsaved, and the document does not close under it.
	[TestMethod]
	public void ATabOfTheOldDocumentThatOpensDuringTheFollow_ClosesWithTheOthers() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartWithALanguageFileAsync();

		await studio.Services.GetRequiredService<DocumentReloadService>().StopAsync(CancellationToken.None);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "English.txt");
		string moved = Path.Combine(studio.ScriptFolder, "Moved.txt");
		var oldUri = DocumentUri.FromLocalPath(path);
		var movedUri = DocumentUri.FromLocalPath(moved);
		EditorTab table = (await documents.OpenAsync(path))!;
		EditorTab? extra = null;

		documents.FollowCheckpoint = async () => extra = await documents.OpenAsync(path, editorId: TextStudioEditor.Id);

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));
		Assert.IsNotNull(extra, "The second editor opened at the checkpoint.");
		Assert.IsNull(documents.Layout.FindTab(oldUri), "No tab of the old document is left.");
		Assert.IsNull(extra.Group, "The extra tab is closed, not left on a document that closed.");
		Assert.AreEqual(1, documents.Layout.FindTabs(movedUri).Count);
		Assert.IsNotNull(table);
	});

	[TestMethod]
	public void ATextTypedIntoATabThatOpensDuringTheFollow_StopsTheFollow_AndIsKept() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StartWithTableAsync(messages);

		await studio.Services.GetRequiredService<DocumentReloadService>().StopAsync(CancellationToken.None);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "English.txt");
		string moved = Path.Combine(studio.ScriptFolder, "Moved.txt");
		EditorTab table = (await documents.OpenAsync(path))!;
		EditorTab? extra = null;

		documents.FollowCheckpoint = async () =>
		{
			extra = await documents.OpenAsync(path, editorId: TextStudioEditor.Id);
			DocumentSession.GetView(extra)!.Editor.Document.Insert(0, "typed ");
		};

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
		Assert.IsNotNull(extra);
		Assert.IsNotNull(extra.Group, "The tab that was typed into stays.");
		Assert.IsTrue(DocumentSession.GetView(extra)!.Editor.Text.StartsWith("typed ", StringComparison.Ordinal));
		CollectionAssert.Contains(documents.Layout.FindTabs(table.DocumentUri).ToList(), table);
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)));
	});

	// Review 5 N-9: a preview tab that follows comes back as a regular tab.
	[TestMethod]
	public void APreviewTabThatFollows_ComesBackAsARegularTab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "PreviewFollow.txt");
		string moved = Path.Combine(studio.Root, "PreviewFollowMoved.txt");

		await File.WriteAllTextAsync(path, "preview\r\n");

		EditorTab? tab = await documents.OpenAsync(path, preview: true);

		Assert.IsTrue(tab!.IsPreview);

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));

		EditorTab followed = documents.Layout.FindTab(DocumentUri.FromLocalPath(moved))!;

		Assert.IsFalse(followed.IsPreview);
		Assert.IsNull(documents.Layout.FindTab(tab.DocumentUri));
	});

	// Review 6 M-1: only a save that the user makes writes a file that is gone; an automation save (a workspace edit of the shell) meets the conflict and leaves the deleted file deleted.
	[TestMethod]
	public void AnAutomationSaveOfAFileThatWasDeleted_DoesNotWriteItAgain_ButASaveOfTheUserDoes() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Deleted.txt", "deleted\r\n");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");
		File.Delete(path);

		Assert.AreEqual(DocumentSessionSaveOutcome.Conflict, (await documents.SaveAsync(tab.DocumentUri, DocumentSaveOrigin.Automation)).Outcome);
		Assert.IsFalse(File.Exists(path), "The deleted file stays deleted.");

		Assert.AreEqual(DocumentSessionSaveOutcome.Saved, (await documents.SaveAsync(tab.DocumentUri)).Outcome);
		Assert.AreEqual("typed deleted\r\n", File.ReadAllText(path));
	});

	// Review 6 S-3: a folder that is gone too (a removed drive) keeps the conflict, which offers Save As, and writes nothing.
	[TestMethod]
	public void ASaveToAFolderThatIsGone_KeepsTheConflict() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string folder = Path.Combine(studio.Root, "Gone");

		_ = Directory.CreateDirectory(folder);

		string path = Path.Combine(folder, "Inside.txt");

		await File.WriteAllTextAsync(path, "inside\r\n");

		EditorTab tab = (await documents.OpenAsync(path))!;

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");
		Directory.Delete(folder, recursive: true);

		Assert.AreEqual(DocumentSessionSaveOutcome.Conflict, (await documents.SaveAsync(tab.DocumentUri)).Outcome);
		Assert.IsFalse(Directory.Exists(folder));
	});

	// A store of bookmarks in memory that tells when a document was saved.
	private sealed class RecordingBookmarkStore : IBookmarkStore
	{
		private readonly Dictionary<DocumentUri, IReadOnlyList<int>> _lines = [];
		private readonly Dictionary<DocumentUri, TaskCompletionSource> _waiting = [];

		public Task NextSave(DocumentUri documentUri)
		{
			var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

			lock (_lines)
				_waiting[documentUri] = source;

			return source.Task;
		}

		public bool TrySave(DocumentUri documentUri, IReadOnlyList<int> bookmarkLineNumbers)
		{
			TaskCompletionSource? source;

			lock (_lines)
			{
				_lines[documentUri] = bookmarkLineNumbers;
				_ = _waiting.Remove(documentUri, out source);
			}

			source?.TrySetResult();

			return true;
		}

		public bool TryLoad(DocumentUri documentUri, out IReadOnlyList<int> bookmarkLineNumbers)
		{
			lock (_lines)
				bookmarkLineNumbers = _lines.GetValueOrDefault(documentUri) ?? [];

			return true;
		}

		// The contract of the real store (BookmarkWorkspaceStore): the entry of the old document replaces the one of the new document, and a new document with no entry to take from the old one
		// is left with none (its entry is removed).
		public bool TryRename(DocumentUri oldDocumentUri, DocumentUri newDocumentUri)
		{
			lock (_lines)
			{
				if (_lines.Remove(oldDocumentUri, out IReadOnlyList<int>? lines))
					_lines[newDocumentUri] = lines;
				else
					_ = _lines.Remove(newDocumentUri);
			}

			return true;
		}

		public bool TryRemove(DocumentUri documentUri)
			=> TrySave(documentUri, []);
	}

	// Review 6 S-4: a bookmark that is toggled on the old tab while the follow runs is stored under the old path. A follow that would move the tab stops (the new tab did not read it), and a
	// follow that stops with an edited new tab kept leaves the toggle in the store: the list from before the follow is not written over it.
	[TestMethod]
	[DataRow(false, false)]
	[DataRow(false, true)]
	[DataRow(true, false)]
	[DataRow(true, true)]
	public void ABookmarkToggledDuringTheFollow_IsNotLost(bool newTabEdited, bool hadABookmark) => WpfTestHost.RunAsync(async () =>
	{
		var store = new RecordingBookmarkStore();
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services =>
		{
			services.AddSingleton<IBookmarkStore>(store);
			services.AddSingleton<IMessageBoxService>(messages);
		});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(EditorTab tab, string path) = await OpenUnwatchedAsync(studio, "Toggle.txt", "a\r\nb\r\n");
		string moved = Path.Combine(studio.Root, "ToggleMoved.txt");
		var movedUri = DocumentUri.FromLocalPath(moved);
		ScriptEditorView view = DocumentSession.GetView(tab)!;

		// The file had a bookmark on its second line before the follow, so the follow moves an entry to the new path.
		if (hadABookmark)
			Assert.IsTrue(store.TrySave(tab.DocumentUri, [2]));

		documents.FollowCheckpoint = async () =>
		{
			Task saved = store.NextSave(tab.DocumentUri);

			view.Editor.CaretOffset = 0;
			view.ToggleBookmark();
			await saved;

			if (newTabEdited)
				DocumentSession.GetView(documents.Layout.FindTab(movedUri))!.Editor.Document.Insert(0, "new ");
		};

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved), "The new tab did not read the bookmark, so the tab stays.");
		Assert.AreSame(tab, documents.Layout.FindTab(tab.DocumentUri));
		CollectionAssert.AreEqual(new[] { 1 }, view.BookmarkedLines.ToArray());
		Assert.IsTrue(store.TryLoad(tab.DocumentUri, out IReadOnlyList<int> lines));
		CollectionAssert.AreEqual(new[] { 1 }, lines.ToArray(), "The toggle is in the store under the old path.");
	});

	// The designers hand their edits over before the look: a file that a designer made dirty is not followed.
	[TestMethod]
	public void AnEditThroughTheDesigner_MakesTheFileDirty_SoItIsNotFollowed() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StudioHarness.StartAsync(
			configure: services => services.AddSingleton<IMessageBoxService>(messages),
			seed: harness =>
			{
				File.WriteAllText(Path.Combine(harness.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
				File.WriteAllText(Path.Combine(harness.ScriptFolder, "English.txt"), "[Strings]\r\nOne\r\nTwo\r\n");
			});

		(EditorTab table, EditorTab text, string path, string moved) = await OpenTableAndTextAsync(studio);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var designer = (StringTableEditor)DocumentSession.EditorOf(table)!;

		designer.ViewModel.Sections[0].Rows[1].Text = "Changed";

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
		Assert.IsNotNull(documents.Layout.FindTab(table.DocumentUri), "The tabs stay at the old path.");
		Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)));
		Assert.IsTrue(documents.IsModified(table.DocumentUri));
		StringAssert.Contains(DocumentSession.GetView(text)!.Editor.Text, "Changed");

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tabs");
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
