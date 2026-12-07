using Moq;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.CodeKit.Editor.Wpf.Bookmarks;
using Nickelony.CodeKit.Editor.Wpf.Folding;
using Nickelony.CodeKit.Editor.Wpf.LineStatus;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using Nickelony.Toolkit.WorkspaceState;
using System.IO;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The margins of the editor host: the bookmarks (commands, wrap-around, the confirmation of clear all, the store), the change
/// markers and the folding margin, and the order they sit in.
/// </summary>
[TestClass]
public class ScriptEditorMarginTests
{
	private static string Lines(int count)
		=> string.Join("\n", Enumerable.Range(1, count).Select(static number => $"line {number}"));

	private static void PutCaretOnLine(ScriptEditorView view, int line)
		=> view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(line).Offset;

	private static int CaretLine(ScriptEditorView view)
		=> view.Editor.TextArea.Caret.Line;

	private static DocumentSnapshot Snapshot(DocumentUri uri, string text)
	{
		return new DocumentSnapshot(
			DocumentKey: new DocumentKey(Guid.NewGuid()),
			DocumentUri: uri,
			DisplayName: "script.txt",
			Version: 0,
			SavedVersion: 0,
			IsDirty: false,
			Text: new StringTextSnapshot(text),
			FileFormat: new TextFileFormat(TextEncoding.Utf8, HasBom: false, LineTerminatorStyle.Lf),
			OnDiskStamp: FileStamp.Missing);
	}

	// The bookmark commands.

	[TestMethod]
	public void ToggleBookmark_MarksTheCaretLineAndASecondToggleClearsIt() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10));

		PutCaretOnLine(view, 4);
		view.ToggleBookmark();

		CollectionAssert.AreEqual(new[] { 4 }, view.BookmarkedLines.ToArray());

		view.ToggleBookmark();

		Assert.AreEqual(0, view.BookmarkedLines.Count);
	});

	[TestMethod]
	public void GoToNextBookmark_MovesFromBookmarkToBookmarkAndWrapsToTheFirst() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10));

		foreach (int line in new[] { 3, 7 })
		{
			PutCaretOnLine(view, line);
			view.ToggleBookmark();
		}

		PutCaretOnLine(view, 1);

		Assert.IsTrue(view.GoToNextBookmark());
		Assert.AreEqual(3, CaretLine(view));

		Assert.IsTrue(view.GoToNextBookmark());
		Assert.AreEqual(7, CaretLine(view));

		Assert.IsTrue(view.GoToNextBookmark(), "after the last bookmark the search wraps");
		Assert.AreEqual(3, CaretLine(view));
	});

	[TestMethod]
	public void GoToPreviousBookmark_MovesFromBookmarkToBookmarkAndWrapsToTheLast() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10));

		foreach (int line in new[] { 3, 7 })
		{
			PutCaretOnLine(view, line);
			view.ToggleBookmark();
		}

		PutCaretOnLine(view, 9);

		Assert.IsTrue(view.GoToPreviousBookmark());
		Assert.AreEqual(7, CaretLine(view));

		Assert.IsTrue(view.GoToPreviousBookmark());
		Assert.AreEqual(3, CaretLine(view));

		Assert.IsTrue(view.GoToPreviousBookmark(), "before the first bookmark the search wraps");
		Assert.AreEqual(7, CaretLine(view));
	});

	[TestMethod]
	public void GoToBookmark_PutsTheCaretAtTheEndOfTheLineLikeTheOldEditor() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10));

		PutCaretOnLine(view, 6);
		view.ToggleBookmark();
		PutCaretOnLine(view, 1);

		view.GoToNextBookmark();

		Assert.AreEqual(view.Editor.Document.GetLineByNumber(6).EndOffset, view.Editor.CaretOffset);
	});

	[TestMethod]
	public void GoToBookmark_WithNoBookmarks_MovesNothingAndSaysSo() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10));

		PutCaretOnLine(view, 5);

		Assert.IsFalse(view.GoToNextBookmark());
		Assert.IsFalse(view.GoToPreviousBookmark());
		Assert.AreEqual(5, CaretLine(view));
	});

	[TestMethod]
	public void Bookmarks_FollowTheEditsOfTheText() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10));

		PutCaretOnLine(view, 5);
		view.ToggleBookmark();

		view.Editor.Document.Insert(0, "new first line\n");

		CollectionAssert.AreEqual(new[] { 6 }, view.BookmarkedLines.ToArray());
	});

	// Clear all asks first.

	[TestMethod]
	public void ClearBookmarks_AsksFirstWithTheTextOfTheOldEditor_AndKeepsTheBookmarksOnNo() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		List<string> asked = [];
		string? askedCaption = null;

		ScriptEditorServices services = new()
		{
			IdentityPolicy = new(),
			ConfirmAsync = (question, caption) =>
			{
				asked.Add(question);
				askedCaption = caption;

				return Task.FromResult(false);
			}
		};

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), services);

		PutCaretOnLine(view, 2);
		view.ToggleBookmark();

		bool cleared = await view.ClearBookmarksAsync();

		Assert.IsFalse(cleared);
		Assert.AreEqual(1, view.BookmarkedLines.Count, "the answer was no");
		CollectionAssert.AreEqual(new[] { "Are you sure you want to clear all bookmarks from the current document?" }, asked);
		Assert.AreEqual("Clear Bookmarks", askedCaption, "The box is titled with the command.");
	});

	[TestMethod]
	public void ClearBookmarks_ClearsEveryBookmarkOnYes() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		int asked = 0;

		ScriptEditorServices services = new()
		{
			IdentityPolicy = new(),
			ConfirmAsync = (_, _) =>
			{
				asked++;

				return Task.FromResult(true);
			}
		};

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), services);

		foreach (int line in new[] { 2, 5, 8 })
		{
			PutCaretOnLine(view, line);
			view.ToggleBookmark();
		}

		Assert.IsTrue(await view.ClearBookmarksAsync());
		Assert.AreEqual(1, asked, "one question, however many bookmarks");
		Assert.AreEqual(0, view.BookmarkedLines.Count);
	});

	[TestMethod]
	public void ClearBookmarks_WithoutAConfirmation_ClearsNothingBecauseTheCommandOpensNoDialog() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10));

		PutCaretOnLine(view, 2);
		view.ToggleBookmark();

		Assert.IsFalse(await view.ClearBookmarksAsync());
		Assert.AreEqual(1, view.BookmarkedLines.Count);
	});

	[TestMethod]
	public void ClearBookmarks_UsesTheLabelTheApplicationSets() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		string? question = null;
		string? caption = null;

		ScriptEditorServices services = new()
		{
			IdentityPolicy = new(),
			Labels = new ScriptEditorLabels { ClearBookmarksPrompt = "Alle Lesezeichen entfernen?", ClearBookmarksCaption = "Lesezeichen entfernen" },
			ConfirmAsync = (text, title) =>
			{
				question = text;
				caption = title;

				return Task.FromResult(false);
			}
		};

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(3), services);

		await view.ClearBookmarksAsync();

		Assert.AreEqual("Alle Lesezeichen entfernen?", question);
		Assert.AreEqual("Lesezeichen entfernen", caption);
	});

	// The store.

	[TestMethod]
	public void Toggle_IsSavedToTheStoreInOrderUnderTheUriOfTheDocument() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		FakeBookmarkStore store = new();

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), new ScriptEditorServices { IdentityPolicy = new(), BookmarkStore = store });

		PutCaretOnLine(view, 2);
		view.ToggleBookmark();
		PutCaretOnLine(view, 6);
		view.ToggleBookmark();

		await view.Bookmarks.PendingSave;

		CollectionAssert.AreEqual(new[] { 2, 6 }, store.Stored(fixture.Uri));
		Assert.AreEqual(2, store.Saves.Count, "each toggle saved once, in order");
		CollectionAssert.AreEqual(new[] { 2 }, store.Saves[0]);
	});

	[TestMethod]
	public void Clear_RemovesTheStoredBookmarks() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		FakeBookmarkStore store = new();

		ScriptEditorServices services = new() { IdentityPolicy = new(), BookmarkStore = store, ConfirmAsync = static (_, _) => Task.FromResult(true) };

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), services);

		PutCaretOnLine(view, 2);
		view.ToggleBookmark();
		await view.ClearBookmarksAsync();
		await view.Bookmarks.PendingSave;

		Assert.AreEqual(0, store.Stored(fixture.Uri).Length);
	});

	[TestMethod]
	public void Attach_RestoresTheStoredBookmarksOfTheDocument() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		FakeBookmarkStore store = new();

		store.Set(fixture.Uri, 2, 4);

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), new ScriptEditorServices { IdentityPolicy = new(), BookmarkStore = store });

		await WpfTest.WaitUntilAsync(() => view.BookmarkedLines.Count == 2, because: "the stored bookmarks");

		CollectionAssert.AreEqual(new[] { 2, 4 }, view.BookmarkedLines.ToArray());
		Assert.AreEqual(0, store.Saves.Count, "a restore is not a change, so it saves nothing");
	});

	[TestMethod]
	public void Attach_BeforeTheTextArrives_RestoresWhenTheDocumentViewReportsTheTextOfTheFile() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		FakeBookmarkStore store = new();

		store.Set(fixture.Uri, 3);

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, string.Empty, new ScriptEditorServices { IdentityPolicy = new(), BookmarkStore = store });

		await WpfTest.SettleAsync(TimeSpan.FromMilliseconds(100));

		Assert.AreEqual(0, view.BookmarkedLines.Count, "no line three in an empty text");
		CollectionAssert.AreEqual(new[] { 3 }, store.Stored(fixture.Uri), "the restore did not delete what is stored");

		await view.DocumentView.OpenAsync(Snapshot(fixture.Uri, Lines(10)));
		await WpfTest.WaitUntilAsync(() => view.BookmarkedLines.Count == 1, because: "the restore after the text arrived");

		CollectionAssert.AreEqual(new[] { 3 }, view.BookmarkedLines.ToArray());
	});

	[TestMethod]
	public void Restore_IntoATextShorterThanTheStoredLines_DoesNotDeleteTheStoredBookmarks() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		FakeBookmarkStore store = new();

		store.Set(fixture.Uri, 2, 40);

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(5), new ScriptEditorServices { IdentityPolicy = new(), BookmarkStore = store });

		await WpfTest.WaitUntilAsync(() => view.BookmarkedLines.Count == 1, because: "the line that exists");
		await view.Bookmarks.PendingSave;

		CollectionAssert.AreEqual(new[] { 2, 40 }, store.Stored(fixture.Uri));
	});

	[TestMethod]
	public void Restore_ThatFinishesAfterTheUserToggled_IsDroppedSoTheUserWins() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		TaskCompletionSource gate = new();
		FakeBookmarkStore store = new() { LoadGate = gate };

		store.Set(fixture.Uri, 2, 4);

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), new ScriptEditorServices { IdentityPolicy = new(), BookmarkStore = store });

		PutCaretOnLine(view, 8);
		view.ToggleBookmark();

		gate.SetResult();

		await WpfTest.SettleAsync(TimeSpan.FromMilliseconds(200));

		CollectionAssert.AreEqual(new[] { 8 }, view.BookmarkedLines.ToArray());
	});

	[TestMethod]
	public void Attach_WithAnotherUri_KeepsTheBookmarksAndStoresThemUnderTheNewDocument() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		FakeBookmarkStore store = new();

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), new ScriptEditorServices { IdentityPolicy = new(), BookmarkStore = store });

		PutCaretOnLine(view, 3);
		view.ToggleBookmark();

		DocumentUri renamed = DocumentUri.FromLocalPath(@"C:\Scripts\renamed.txt");

		view.Attach(renamed, LanguageFeatures.None);
		await view.Bookmarks.PendingSave;

		CollectionAssert.AreEqual(new[] { 3 }, view.BookmarkedLines.ToArray());
		CollectionAssert.AreEqual(new[] { 3 }, store.Stored(renamed));
	});

	[TestMethod]
	public void Toggle_WhenTheStoreThrows_LeavesTheEditorWorking() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		FakeBookmarkStore store = new() { Throws = true };

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), new ScriptEditorServices { IdentityPolicy = new(), BookmarkStore = store });

		PutCaretOnLine(view, 3);
		view.ToggleBookmark();

		await view.Bookmarks.PendingSave;

		CollectionAssert.AreEqual(new[] { 3 }, view.BookmarkedLines.ToArray());
	});

	[TestMethod]
	public void Attach_WhenTheStoreCannotLoad_LogsAWarning_AndTheEditorStaysWithoutBookmarks() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		FakeBookmarkStore store = new() { LoadFails = true };
		WarningCounter logger = new();

		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10), new ScriptEditorServices { IdentityPolicy = new(), BookmarkStore = store, Logger = logger });

		await WpfTest.WaitUntilAsync(() => logger.Warnings > 0, because: "the failed load is a warning like a failed save");

		Assert.AreEqual(0, view.BookmarkedLines.Count);
	});

	private sealed class WarningCounter : Microsoft.Extensions.Logging.ILogger
	{
		private int _warnings;

		public int Warnings => Volatile.Read(ref _warnings);

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

		public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel == Microsoft.Extensions.Logging.LogLevel.Warning)
				_ = Interlocked.Increment(ref _warnings);
		}
	}

	[TestMethod]
	public void TheStateFolderStore_KeepsTheBookmarksOfTheDocumentAcrossViews() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		string stateFolder = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"), "state");

		try
		{
			// The location of the store is the application's: here a temporary state folder next to a root that is not on disk.
			WorkspaceStateStore workspace = new(@"C:\Scripts", stateFolder, LocalPathComparisonPolicy.CaseInsensitive);
			ScriptEditorServices services = new() { IdentityPolicy = new(), BookmarkStore = new BookmarkWorkspaceStore(workspace) };

			using (ScriptEditorView first = fixture.CreateView(LanguageFeatures.None, Lines(10), services))
			{
				PutCaretOnLine(first, 5);
				first.ToggleBookmark();

				await first.Bookmarks.PendingSave;
			}

			Assert.IsTrue(File.Exists(Path.Combine(stateFolder, "bookmarks.json")));

			using ScriptEditorView second = fixture.CreateView(LanguageFeatures.None, Lines(10), services);

			await WpfTest.WaitUntilAsync(() => second.BookmarkedLines.Count == 1, because: "the bookmarks of the first view");

			CollectionAssert.AreEqual(new[] { 5 }, second.BookmarkedLines.ToArray());
		}
		finally
		{
			string? parent = Path.GetDirectoryName(stateFolder);

			if (parent is not null && Directory.Exists(parent))
				Directory.Delete(parent, recursive: true);
		}
	});

	// The change markers.

	[TestMethod]
	public void ChangedLines_FollowTheSavedTextThatTheDocumentViewReports() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateDetachedView();

		await view.DocumentView.OpenAsync(Snapshot(fixture.Uri, Lines(6)));

		Assert.AreEqual(0, view.ChangedLines.Count, "the text is the text of the file");

		view.Editor.Document.Replace(view.Editor.Document.GetLineByNumber(3), "line three, edited");
		view.Editor.Document.Insert(view.Editor.Document.TextLength, "\nappended");

		CollectionAssert.AreEqual(new[] { 3, 7 }, view.ChangedLines.ToArray());
	});

	// The margins.

	[TestMethod]
	public void Margins_SitInOrder_BookmarksFirst_ChangeMarkers_ThenTheFoldingChevronsOfTheSession() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();

		using ScriptEditorView view = fixture.CreateView(
			new LanguageFeatures { Folding = Mock.Of<IFoldingRangeProvider>() },
			Lines(10));

		List<Type> margins = [.. view.Editor.TextArea.LeftMargins.Select(static margin => margin.GetType())];

		Assert.AreEqual(typeof(BookmarkMargin), margins[0]);

		int change = margins.IndexOf(typeof(ChangeMarkerMargin));
		int folding = margins.IndexOf(typeof(FoldingChevronMargin));

		Assert.IsTrue(change > 0, "the change markers are in the gutter");
		Assert.IsTrue(folding > change, "the folding margin is the last one, next to the text");
	});

	[TestMethod]
	public void Margins_AreTheEditorsForItsWholeLife_ARenameRebuildsOnlyTheFoldingMargin() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();

		LanguageFeatures features = new() { Folding = Mock.Of<IFoldingRangeProvider>() };
		using ScriptEditorView view = fixture.CreateView(features, Lines(10));

		BookmarkMargin bookmarks = view.Editor.TextArea.LeftMargins.OfType<BookmarkMargin>().Single();
		ChangeMarkerMargin changes = view.Editor.TextArea.LeftMargins.OfType<ChangeMarkerMargin>().Single();
		FoldingChevronMargin foldingBefore = view.Editor.TextArea.LeftMargins.OfType<FoldingChevronMargin>().Single();

		view.Attach(DocumentUri.FromLocalPath(@"C:\Scripts\renamed.txt"), features);

		Assert.AreSame(bookmarks, view.Editor.TextArea.LeftMargins.OfType<BookmarkMargin>().Single());
		Assert.AreSame(changes, view.Editor.TextArea.LeftMargins.OfType<ChangeMarkerMargin>().Single());
		Assert.AreNotSame(foldingBefore, view.Editor.TextArea.LeftMargins.OfType<FoldingChevronMargin>().Single());
	});

	[TestMethod]
	public void Dispose_RemovesTheBookmarkAndChangeMarginsAndTheirTrackers() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, Lines(10));

		view.Dispose();

		Assert.IsFalse(view.Editor.TextArea.LeftMargins.OfType<BookmarkMargin>().Any());
		Assert.IsFalse(view.Editor.TextArea.LeftMargins.OfType<ChangeMarkerMargin>().Any());
	});

	/// <summary>
	/// A store that keeps the lines in memory and records each save; a gate holds the loads, and a flag makes every call throw.
	/// </summary>
	private sealed class FakeBookmarkStore : IBookmarkStore
	{
		private readonly Dictionary<DocumentUri, int[]> _entries = [];
		private readonly object _lock = new();

		public List<int[]> Saves { get; } = [];

		public TaskCompletionSource? LoadGate { get; init; }

		public bool Throws { get; init; }

		public bool LoadFails { get; init; }

		public int[] Stored(DocumentUri uri)
		{
			lock (_lock)
				return _entries.TryGetValue(uri, out int[]? lines) ? lines : [];
		}

		public void Set(DocumentUri uri, params int[] lines)
		{
			lock (_lock)
				_entries[uri] = lines;
		}

		public bool TrySave(DocumentUri documentUri, IReadOnlyList<int> bookmarkLineNumbers)
		{
			if (Throws)
				throw new IOException("The state folder is read-only.");

			lock (_lock)
			{
				_entries[documentUri] = [.. bookmarkLineNumbers];
				Saves.Add([.. bookmarkLineNumbers]);
			}

			return true;
		}

		public bool TryLoad(DocumentUri documentUri, out IReadOnlyList<int> bookmarkLineNumbers)
		{
			bookmarkLineNumbers = Stored(documentUri);

			return true;
		}

		public bool TryRename(DocumentUri oldDocumentUri, DocumentUri newDocumentUri)
			=> true;

		public async Task<BookmarkLoadResult> LoadAsync(DocumentUri documentUri, CancellationToken cancellationToken = default)
		{
			if (LoadGate is { } gate)
				await gate.Task;

			return new BookmarkLoadResult(Succeeded: !LoadFails, Stored(documentUri));
		}
	}
}
