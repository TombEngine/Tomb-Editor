using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Windows.Threading;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.ChangeReview;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The review of a proposed change: the user chooses the hunks, only the chosen ones are applied, as one unsaved undo step, the
/// description of the change is a cleaned line, a document that cannot be opened or that changed under the review refuses the whole change, and a second proposal waits.
/// </summary>
[TestClass]
public class ChangeReviewerTests
{
	private const string TenLines = "line 1\r\nline 2\r\nline 3\r\nline 4\r\nline 5\r\nline 6\r\nline 7\r\nline 8\r\nline 9\r\nline 10\r\n";

	private static async Task<(StudioHarness Studio, ScriptedChangeReviewPrompt Prompt)> StartAsync()
	{
		var prompt = new ScriptedChangeReviewPrompt();

		StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, "Notes.txt"), TenLines),
			configure: services => services.AddSingleton<IChangeReviewPrompt>(prompt));

		return (studio, prompt);
	}

	private static Func<DocumentUri, CancellationToken, Task<string?>> ReaderOf(StudioHarness studio)
	{
		var access = studio.Services.GetRequiredService<DocumentAccess>();

		return async (uri, cancellationToken) =>
		{
			ITextSnapshot? snapshot = await access.GetSnapshotAsync(uri.LocalPath!, cancellationToken);

			return snapshot?.GetText(0, snapshot.TextLength);
		};
	}

	private static ChangeProposal Request(string title, string path, string text)
		=> new("a formatter", title, [new ProposedText(DocumentUri.FromLocalPath(path), text)]);

	[TestMethod]
	public void OnlyTheHunksThatTheUserChose_AreApplied_AsOneUnsavedUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");
			string proposed = TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal).Replace("line 9\r\n", "NINE\r\n", StringComparison.Ordinal);

			// The user keeps the second hunk only.
			prompt.Answer = static model =>
			{
				Assert.AreEqual(2, model.HunkCount);
				model.Documents[0].Hunks[0].IsAccepted = false;

				return Task.FromResult(true);
			};

			ChangeChoice choice = await review.ReviewAsync(Request("Rename two lines", path, proposed), ReaderOf(studio), CancellationToken.None);

			DocumentChange decision = choice.Documents.Single();

			Assert.AreEqual(1, decision.AcceptedCount);
			Assert.AreEqual(2, decision.Hunks.Count);
			Assert.IsTrue(choice.IsAccepted);
			Assert.IsFalse(choice.IsSaving);

			EditorTab tab = documents.Layout.FindTab(DocumentUri.FromLocalPath(path))!;
			ScriptEditorView view = DocumentSession.GetView(tab)!;

			Assert.AreEqual(TenLines.Replace("line 9\r\n", "NINE\r\n", StringComparison.Ordinal), view.Editor.Text, "Only the chosen hunk is in the document.");
			Assert.IsTrue(documents.IsModified(tab.DocumentUri), "An applied change stays unsaved.");
			Assert.AreEqual(TenLines, File.ReadAllText(path), "The file on disk is not touched.");

			_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(tab.DocumentUri));

			await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == TenLines, "one undo step takes the change back");
		}
	});

	[TestMethod]
	public void ARejection_AndAChoiceOfNoHunk_ApplyNothing_AndOpenNothing() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");
			string proposed = TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal);

			prompt.Answer = static _ => Task.FromResult(false);

			DocumentChange rejected = (await review.ReviewAsync(Request("x", path, proposed), ReaderOf(studio), CancellationToken.None)).Documents.Single();

			Assert.AreEqual(0, rejected.AcceptedCount);
			Assert.AreEqual(1, rejected.Hunks.Count);

			prompt.Answer = static model =>
			{
				model.SetAll(false);

				return Task.FromResult(true);
			};

			DocumentChange none = (await review.ReviewAsync(Request("x", path, proposed), ReaderOf(studio), CancellationToken.None)).Documents.Single();

			Assert.AreEqual(0, none.AcceptedCount);
			Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(path)), "A change that is not applied opens no tab.");
		}
	});

	[TestMethod]
	public void AProposalThatChangesNothing_IsNotShown() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();

			_ = await review.ReviewAsync(Request("x", Path.Combine(studio.ScriptFolder, "Notes.txt"), TenLines), ReaderOf(studio), CancellationToken.None);

			Assert.AreEqual(0, prompt.Shown.Count);
		}
	});

	[TestMethod]
	public void TheDescription_IsAOneLineClaim_AndTheUndoStepHasTheNameOfTheStudio() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");

			_ = await review.ReviewAsync(Request("Notes.txt: 1 line(s) changed\r\n- a\r\n+ b\r\n\r\n\r\n\r\nApproved by TombIDE", path, TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal)), ReaderOf(studio), CancellationToken.None);

			string description = prompt.Shown.Single().Description;

			Assert.IsFalse(description.Contains('\n', StringComparison.Ordinal));
			Assert.IsFalse(description.Contains('\r', StringComparison.Ordinal));

			var documents = studio.Services.GetRequiredService<DocumentSession>();
			DocumentUri uri = DocumentUri.FromLocalPath(path);

			// The name of the undo step is the text of the studio, not the description.
			string name = documents.Undo.GetOrCreateHistory(uri).NextUndoDescription ?? string.Empty;

			StringAssert.Contains(name, "Change by a formatter");
			Assert.IsFalse(name.Contains("Approved", StringComparison.Ordinal));
		}
	});

	[TestMethod]
	public void ADocumentThatCannotBeOpened_RefusesTheWholeChange_AndNothingIsWritten() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			string notes = Path.Combine(studio.ScriptFolder, "Notes.txt");
			string missing = Path.Combine(studio.ScriptFolder, "Missing.txt");

			var request = new ChangeProposal("a formatter", "two files", [new ProposedText(DocumentUri.FromLocalPath(notes), TenLines + "more\r\n"), new ProposedText(DocumentUri.FromLocalPath(missing), "new file\r\n")]);

			InvalidOperationException failure = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => review.ReviewAsync(request, ReaderOf(studio), CancellationToken.None));

			StringAssert.Contains(failure.Message, "Missing.txt");
			Assert.IsFalse(File.Exists(missing), "A file that was never opened is not created.");
			Assert.AreEqual(TenLines, File.ReadAllText(notes), "The other document is not written.");
			Assert.AreEqual(1, prompt.Shown.Count);
		}
	});

	[TestMethod]
	public void ADocumentThatChangedUnderTheReview_RefusesTheWholeChange() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");
			DocumentUri uri = DocumentUri.FromLocalPath(path);

			EditorTab tab = (await documents.OpenAsync(path))!;
			ScriptEditorView view = DocumentSession.GetView(tab)!;

			// While the user reads the review, the document changes (a reload, a command, the user typing).
			prompt.Answer = async _ =>
			{
				DocumentEditResult typed = await documents.ApplyEditAsync(new WorkspaceEdit([new TextDocumentEdit(uri, [new TextEdit(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0)), "typed ")])]), "typing", saveOpenCleanDocuments: false, CancellationToken.None);

				Assert.IsTrue(typed.Succeeded);

				return true;
			};

			InvalidOperationException failure = await Assert.ThrowsExceptionAsync<InvalidOperationException>(
				() => review.ReviewAsync(Request("x", path, TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal)), ReaderOf(studio), CancellationToken.None));

			StringAssert.Contains(failure.Message, "changed");
			Assert.AreEqual("typed " + TenLines, view.Editor.Text, "The proposal did not land on text that it was not computed for.");
		}
	});

	[TestMethod]
	public void ASecondProposal_WaitsForTheFirst() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");
			var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

			prompt.Answer = _ => gate.Task;

			Task<ChangeChoice> first = review.ReviewAsync(Request("first", path, TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal)), ReaderOf(studio), CancellationToken.None);
			Task<ChangeChoice> second = review.ReviewAsync(Request("second", path, TenLines.Replace("line 3\r\n", "THREE\r\n", StringComparison.Ordinal)), ReaderOf(studio), CancellationToken.None);

			await WpfTestHost.WaitUntilAsync(() => prompt.Shown.Count == 1, "the first review is shown");
			await Task.Delay(200);

			Assert.AreEqual(1, prompt.Shown.Count, "Only one change is under review at a time.");
			Assert.IsFalse(second.IsCompleted);

			prompt.Answer = static _ => Task.FromResult(false);
			gate.SetResult(false);

			_ = await first;
			_ = await second;

			Assert.AreEqual(2, prompt.Shown.Count);
		}
	});

	[TestMethod]
	public void AProposalThatWaitedForAnotherReview_IsRefused_WhenTheFirstChangedTheDocument() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");
			var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

			// Both proposals were built from the original text (the library reads the document before the hook waits); the user applies the first while the second waits.
			prompt.Answer = _ => gate.Task;

			// The reads of the text are counted: the first review reads three times (before and after the wait for the turn, and before the window), the second once before it waits.
			int reads = 0;
			Func<DocumentUri, CancellationToken, Task<string?>> read = ReaderOf(studio);
			Func<DocumentUri, CancellationToken, Task<string?>> counting = (uri, cancellationToken) =>
			{
				_ = Interlocked.Increment(ref reads);

				return read(uri, cancellationToken);
			};

			Task<ChangeChoice> first = review.ReviewAsync(Request("first", path, TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal)), counting, CancellationToken.None);

			await WpfTestHost.WaitUntilAsync(() => prompt.Shown.Count == 1, "the first review is shown");

			Task<ChangeChoice> second = review.ReviewAsync(Request("second", path, TenLines.Replace("line 9\r\n", "NINE\r\n", StringComparison.Ordinal)), counting, CancellationToken.None);

			await WpfTestHost.WaitUntilAsync(() => Volatile.Read(ref reads) == 4, "the second review read the text and waits for the first");

			gate.SetResult(true);

			Assert.AreEqual(1, (await first).Documents.Single().AcceptedCount);

			InvalidOperationException failure = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => second);

			StringAssert.Contains(failure.Message, "changed");
			Assert.AreEqual(1, prompt.Shown.Count, "The second proposal was never shown: diffed against the text after the first it would have listed every line of the first as removed.");

			EditorTab tab = documents.Layout.FindTab(DocumentUri.FromLocalPath(path))!;

			Assert.AreEqual(TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal), DocumentSession.GetView(tab)!.Editor.Text, "Only the first change is in the document.");
		}
	});

	[TestMethod]
	public void TheReviewNamesEachFileByItsPathBelowTheScriptFolder_AndByTheWholePathWhenItIsNotBelowIt() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			string nested = Path.Combine(studio.ScriptFolder, "Levels", "Notes.txt");
			string elsewhere = Path.Combine(studio.Root, "Elsewhere", "Notes.txt");

			foreach (string file in new[] { nested, elsewhere })
			{
				_ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
				File.WriteAllText(file, TenLines);
			}

			prompt.Answer = static _ => Task.FromResult(false);

			var request = new ChangeProposal(
				"a formatter",
				"three files",
				[
					new ProposedText(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Notes.txt")), TenLines + "a\r\n"),
					new ProposedText(DocumentUri.FromLocalPath(nested), TenLines + "b\r\n"),
					new ProposedText(DocumentUri.FromLocalPath(elsewhere), TenLines + "c\r\n")
				]);

			_ = await review.ReviewAsync(request, ReaderOf(studio), CancellationToken.None);

			CollectionAssert.AreEqual(new[] { "Notes.txt", Path.Combine("Levels", "Notes.txt"), Path.GetFullPath(elsewhere) }, prompt.Shown.Single().Documents.Select(static document => document.DisplayPath).ToArray());
		}
	});

	[TestMethod]
	public void AProposalOverTheLineCap_IsRefusedWithTheReason_AndIsNeverShown() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");

			string atTheCap = string.Concat(Enumerable.Repeat("x\r\n", ChangeReviewer.MaxLinesPerDocument - 1));
			string overTheCap = string.Concat(Enumerable.Repeat("x\r\n", ChangeReviewer.MaxLinesPerDocument + 1));

			prompt.Answer = static _ => Task.FromResult(false);
			_ = await review.ReviewAsync(Request("at the cap", path, atTheCap), ReaderOf(studio), CancellationToken.None);

			Assert.AreEqual(1, prompt.Shown.Count, "A proposal at the cap is reviewed.");

			InvalidOperationException lines = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => review.ReviewAsync(Request("over", path, overTheCap), ReaderOf(studio), CancellationToken.None));

			StringAssert.Contains(lines.Message, "too large");
			StringAssert.Contains(lines.Message, "Notes.txt");

			InvalidOperationException characters = await Assert.ThrowsExceptionAsync<InvalidOperationException>(
				() => review.ReviewAsync(Request("long", path, new string('y', ChangeReviewer.MaxCharactersPerDocument + 1)), ReaderOf(studio), CancellationToken.None));

			StringAssert.Contains(characters.Message, "too large");
			Assert.AreEqual(1, prompt.Shown.Count, "A refused proposal is never shown.");
		}
	});

	[TestMethod]
	public void ALargeProposal_IsDiffedOffTheUiThread_SoTheDispatcherKeepsAnswering() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");

			// Every line differs, which is the slowest case of the line differ; it runs into its time budget.
			File.WriteAllText(path, string.Concat(Enumerable.Range(0, 30000).Select(static i => "old " + i + "\r\n")));

			string proposed = string.Concat(Enumerable.Range(0, 30000).Select(static i => "new " + (i * 7) + "\r\n"));

			prompt.Answer = static _ => Task.FromResult(false);

			using var probe = Performance.UiStallProbe.Start(WpfTestHost.Dispatcher);
			var clock = System.Diagnostics.Stopwatch.StartNew();

			probe.Reset();

			// The diff starts once the current text is read; the ping below must not be answered during the read.
			var read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			Func<DocumentUri, CancellationToken, Task<string?>> reader = ReaderOf(studio);

			var reviewing = review.ReviewAsync(Request("rewrite", path, proposed), async (uri, cancellationToken) =>
			{
				string? text = await reader(uri, cancellationToken);

				read.TrySetResult();

				return text;
			}, CancellationToken.None);

			await read.Task;

			// The dispatcher answers while the proposal is diffed: a ping at Background priority runs before the review ends. A diff on the UI thread
			// would hold the ping until it ended. This is the contract; the longest stall is only reported, because load on the machine (other test
			// hosts, thread-pool delays of the probe, garbage collections of the large texts) lengthens any pause and made a fixed bound flaky.
			await Dispatcher.Yield(DispatcherPriority.Background);

			bool answeredWhileDiffing = !reviewing.IsCompleted;

			_ = await reviewing;

			double elapsed = clock.Elapsed.TotalMilliseconds;

			// A ping that waited behind a long operation runs after the continuations that the operation queued at a higher priority, so give it the time to run before reading the longest.
			await Task.Delay(300);

			probe.Report("change review: diff of a 30000 line proposal", elapsed);

			Assert.AreEqual(1, prompt.Shown.Count);
			Assert.IsTrue(elapsed > 300, $"The diff is meant to be slow enough to show a stall, and took {elapsed:F0} ms.");
			Assert.IsTrue(answeredWhileDiffing, $"The dispatcher did not answer while the proposal was diffed (longest stall {probe.MaxMilliseconds:F0} ms).");
		}
	});

	[TestMethod]
	public void AChoice_ChangesNothingItself_AndSaysWhetherTheUserWantsToSave() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");
			ChangeProposal proposal = Request("Rename a line", path, TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal)) with { OffersToSave = true };

			prompt.Answer = static model =>
			{
				Assert.IsFalse(model.IsSaving, "The user says so, not the one who proposes.");
				model.IsSaving = true;

				return Task.FromResult(true);
			};

			ChangeChoice choice = await review.ChooseAsync(proposal, ReaderOf(studio), CancellationToken.None);

			Assert.IsTrue(choice.IsAccepted);
			Assert.IsTrue(choice.IsSaving);
			Assert.AreEqual(1, choice.Documents.Single().AcceptedCount);
			Assert.AreEqual(TenLines, File.ReadAllText(path));
			Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(path)));

			// Nobody asked, so nothing is saved.
			choice = await review.ChooseAsync(proposal with { OffersToSave = false }, ReaderOf(studio), CancellationToken.None);
			Assert.IsFalse(choice.IsSaving);
		}
	});

	[TestMethod]
	public void AChoice_NamesWhatIsInTheWay_InsteadOfShowingTheChange() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedChangeReviewPrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<IChangeReviewer>();
			var uri = DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Notes.txt"));

			async Task AssertRefusedAsync(ChangeReviewProblem problem, params ProposedText[] texts)
			{
				ChangeChoice choice = await review.ChooseAsync(new ChangeProposal("a formatter", "Tidy up", texts), ReaderOf(studio), CancellationToken.None);

				Assert.AreEqual(problem, choice.Refusal?.Problem);
				Assert.IsFalse(choice.IsAccepted);
			}

			await AssertRefusedAsync(ChangeReviewProblem.DocumentChanged, new ProposedText(uri, "new") { BaseText = "not the text of the file" });
			await AssertRefusedAsync(ChangeReviewProblem.DocumentNamedTwice, new ProposedText(uri, "new"), new ProposedText(uri, "other"));
			await AssertRefusedAsync(ChangeReviewProblem.TooLarge, new ProposedText(uri, new string('\n', ChangeReviewer.MaxLinesPerDocument)));

			Assert.AreEqual(0, prompt.Shown.Count);
		}
	});

	[TestMethod]
	public void TheWindowOffersToSave_OnlyWhenTheProposalDoes() => WpfTestHost.RunAsync(async () =>
	{
		await Task.Yield();

		foreach (bool offers in new[] { false, true })
		{
			var model = new ChangeReviewModel(new ChangeReviewTexts("Review", "Intro", "Label"), "Fix a line", [DocumentChange.Create(DocumentUri.FromLocalPath(Path.Combine(Path.GetTempPath(), "Script.txt")), "Script.txt", "a\r\n", "b\r\n", static (line, removed, added) => $"Line {line}")]) { OffersToSave = offers };
			var window = new ChangeReviewWindow(model);

			try
			{
				window.Show();
				window.UpdateLayout();

				Assert.AreEqual("Review", window.Title);
				Assert.AreEqual(offers, window.SaveBox.IsVisible);

				window.SaveBox.IsChecked = true;
				Assert.IsTrue(model.IsSaving);
			}
			finally
			{
				window.Close();
			}
		}
	});

	[TestMethod]
	public void TheWindowVirtualizesAHugeChange_SoOnlyTheVisibleRowsAreElements() => WpfTestHost.RunAsync(async () =>
	{
		await Task.Yield();

		string oldText = string.Concat(Enumerable.Range(0, 20000).Select(static i => "old " + i + "\r\n"));
		string newText = string.Concat(Enumerable.Range(0, 20000).Select(static i => "new " + i + "\r\n"));
		var model = new ChangeReviewModel(new ChangeReviewTexts("Review", "Intro", "Label"), "Rewrite", [DocumentChange.Create(DocumentUri.FromLocalPath(Path.Combine(Path.GetTempPath(), "Big.txt")), "Big.txt", oldText, newText, static (line, removed, added) => $"Line {line}")]);
		var window = new ChangeReviewWindow(model);

		try
		{
			window.Show();
			window.UpdateLayout();

			int blocks = CountTextBlocks(window);

			Assert.IsTrue(model.Rows.Count > 40000);
			Assert.IsTrue(blocks > 5, "The visible rows are drawn.");
			Assert.IsTrue(blocks < 400, $"{blocks} text blocks exist for {model.Rows.Count} rows: the list is not virtualized.");
		}
		finally
		{
			window.Close();
		}

		static int CountTextBlocks(System.Windows.DependencyObject parent)
		{
			int count = parent is System.Windows.Controls.TextBlock ? 1 : 0;

			for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
				count += CountTextBlocks(System.Windows.Media.VisualTreeHelper.GetChild(parent, i));

			return count;
		}
	});

	[TestMethod]
	public void TheWindowListsEveryHunkWithItsLines_AndTheChoiceReachesTheModel() => WpfTestHost.RunAsync(async () =>
	{
		await Task.Yield();

		string oldText = string.Join("\r\n", Enumerable.Range(1, 60).Select(static i => "line " + i)) + "\r\n";
		string newText = oldText.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal).Replace("line 59\r\n", "FIFTY NINE\r\n", StringComparison.Ordinal);
		var model = new ChangeReviewModel(new ChangeReviewTexts("Review", "Intro", "Label"), "Fix two lines", [DocumentChange.Create(DocumentUri.FromLocalPath(Path.Combine(Path.GetTempPath(), "Script.txt")), "Script.txt", oldText, newText, static (line, removed, added) => $"Line {line}: -{removed} +{added}")]);
		var window = new ChangeReviewWindow(model);

		try
		{
			window.Show();
			window.UpdateLayout();

			var texts = new List<string>();

			Collect(window, texts);

			CollectionAssert.IsSubsetOf(new[] { "Line 2: -1 +1", "Line 59: -1 +1", "- line 2", "+ TWO", "- line 59", "+ FIFTY NINE", "Script.txt", "Fix two lines" }, texts);

			model.Documents[0].Hunks[0].IsAccepted = false;
			model.ApplyCommand.Execute(null);

			Assert.IsTrue(window.IsApplied);
			Assert.AreEqual(1, model.AcceptedCount);
		}
		finally
		{
			window.Close();
		}

		static void Collect(System.Windows.DependencyObject parent, List<string> texts)
		{
			for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
			{
				System.Windows.DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);

				switch (child)
				{
					case System.Windows.Controls.TextBlock block:
						texts.Add(string.Concat(block.Inlines.OfType<System.Windows.Documents.Run>().Select(static run => run.Text)) is { Length: > 0 } joined ? joined : block.Text);
						break;
					case System.Windows.Controls.CheckBox { Content: string content }:
						texts.Add(content);
						break;
				}

				Collect(child, texts);
			}
		}
	});

	[TestMethod]
	public void AWindowWhoseRequestIsCanceled_ClosesOrDoesNotOpen() => WpfTestHost.RunAsync(async () =>
	{
		var prompt = new WpfChangeReviewPrompt(UiDispatcher.FromCurrent(), new ProjectScope());
		var model = new ChangeReviewModel(new ChangeReviewTexts("", "", ""), "", []);
		using var cancellation = new CancellationTokenSource();

		// The dialog runs this as soon as it is there.
		_ = WpfTestHost.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
		{
			Assert.IsTrue(prompt.IsBlocked, "No other one can open now.");
			cancellation.Cancel();
		});

		Assert.IsFalse(prompt.IsBlocked);
		Assert.IsFalse(await prompt.ShowAsync(model, cancellation.Token));
		Assert.IsFalse(prompt.IsBlocked);

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => prompt.ShowAsync(model, cancellation.Token));
	});
}
