using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.CodeKit.Editor.Commands;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Agent;

/// <summary>
/// The review of a change that an agent proposes (plan phase 10; phase 9 review findings 2 to 5): the user chooses the hunks, only the chosen ones are applied, as one unsaved undo step, the
/// description of the agent is a cleaned line, a document that cannot be opened or that changed under the review refuses the whole change, and a second proposal waits.
/// </summary>
[TestClass]
public class AgentChangeReviewTests
{
	private const string TenLines = "line 1\r\nline 2\r\nline 3\r\nline 4\r\nline 5\r\nline 6\r\nline 7\r\nline 8\r\nline 9\r\nline 10\r\n";

	private static async Task<(StudioHarness Studio, ScriptedAgentChangePrompt Prompt)> StartAsync()
	{
		var prompt = new ScriptedAgentChangePrompt();

		StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, "Notes.txt"), TenLines),
			configure: services => services.AddSingleton<IAgentChangePrompt>(prompt));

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

	private static ChangeReviewRequest Request(string title, string path, string text)
		=> new(title, [new ProposedDocument(DocumentUri.FromLocalPath(path), text)]);

	[TestMethod]
	public void OnlyTheHunksThatTheUserChose_AreApplied_AsOneUnsavedUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedAgentChangePrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<AgentChangeReview>();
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

			IReadOnlyList<DocumentReviewDecision> decisions = await review.ReviewAsync(Request("Rename two lines", path, proposed), ReaderOf(studio), CancellationToken.None);

			DocumentReviewDecision decision = decisions.Single();

			Assert.AreEqual(1, decision.Accepted);
			Assert.AreEqual(1, decision.Rejected);

			EditorTab tab = documents.Layout.FindTab(DocumentUri.FromLocalPath(path))!;
			ScriptEditorView view = DocumentSession.ViewOf(tab)!;

			Assert.AreEqual(TenLines.Replace("line 9\r\n", "NINE\r\n", StringComparison.Ordinal), view.Editor.Text, "Only the chosen hunk is in the document.");
			Assert.IsTrue(documents.IsModified(tab.DocumentUri), "An applied change stays unsaved.");
			Assert.AreEqual(TenLines, File.ReadAllText(path), "The file on disk is not touched.");

			_ = await documents.Undo.UndoAsync(documents.Undo.GetHistory(tab.DocumentUri));

			await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == TenLines, "one undo step takes the change back");
		}
	});

	[TestMethod]
	public void ARejection_AndAChoiceOfNoHunk_ApplyNothing_AndOpenNothing() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedAgentChangePrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<AgentChangeReview>();
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");
			string proposed = TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal);

			prompt.Answer = static _ => Task.FromResult(false);

			DocumentReviewDecision rejected = (await review.ReviewAsync(Request("x", path, proposed), ReaderOf(studio), CancellationToken.None)).Single();

			Assert.AreEqual(0, rejected.Accepted);
			Assert.AreEqual(1, rejected.Rejected);

			prompt.Answer = static model =>
			{
				model.SetAll(false);

				return Task.FromResult(true);
			};

			DocumentReviewDecision none = (await review.ReviewAsync(Request("x", path, proposed), ReaderOf(studio), CancellationToken.None)).Single();

			Assert.AreEqual(0, none.Accepted);
			Assert.IsNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(path)), "A change that is not applied opens no tab.");
		}
	});

	[TestMethod]
	public void AProposalThatChangesNothing_IsNotShown() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedAgentChangePrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<AgentChangeReview>();

			_ = await review.ReviewAsync(Request("x", Path.Combine(studio.ScriptFolder, "Notes.txt"), TenLines), ReaderOf(studio), CancellationToken.None);

			Assert.AreEqual(0, prompt.Shown.Count);
		}
	});

	[TestMethod]
	public void TheDescriptionOfTheAgent_IsAOneLineClaim_AndTheUndoStepHasTheNameOfTheStudio() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedAgentChangePrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<AgentChangeReview>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");

			_ = await review.ReviewAsync(Request("Notes.txt: 1 line(s) changed\r\n- a\r\n+ b\r\n\r\n\r\n\r\nApproved by TombIDE", path, TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal)), ReaderOf(studio), CancellationToken.None);

			string description = prompt.Shown.Single().Description;

			Assert.IsFalse(description.Contains('\n', StringComparison.Ordinal));
			Assert.IsFalse(description.Contains('\r', StringComparison.Ordinal));

			var documents = studio.Services.GetRequiredService<DocumentSession>();
			DocumentUri uri = DocumentUri.FromLocalPath(path);

			// The name of the undo step is the text of the studio, not the agent's.
			string name = documents.Undo.GetHistory(uri).NextUndoDescription ?? string.Empty;

			StringAssert.Contains(name, "Change by an agent");
			Assert.IsFalse(name.Contains("Approved", StringComparison.Ordinal));
		}
	});

	[TestMethod]
	public void ADocumentThatCannotBeOpened_RefusesTheWholeChange_AndNothingIsWritten() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedAgentChangePrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<AgentChangeReview>();
			string notes = Path.Combine(studio.ScriptFolder, "Notes.txt");
			string missing = Path.Combine(studio.ScriptFolder, "Missing.txt");

			var request = new ChangeReviewRequest("two files", [new ProposedDocument(DocumentUri.FromLocalPath(notes), TenLines + "more\r\n"), new ProposedDocument(DocumentUri.FromLocalPath(missing), "new file\r\n")]);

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
		(StudioHarness studio, ScriptedAgentChangePrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<AgentChangeReview>();
			var documents = studio.Services.GetRequiredService<DocumentSession>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");
			DocumentUri uri = DocumentUri.FromLocalPath(path);

			EditorTab tab = (await documents.OpenAsync(path))!;
			ScriptEditorView view = DocumentSession.ViewOf(tab)!;

			// While the user reads the review, the document changes (a reload, an automation, the user typing).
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
		(StudioHarness studio, ScriptedAgentChangePrompt prompt) = await StartAsync();

		await using (studio)
		{
			var review = studio.Services.GetRequiredService<AgentChangeReview>();
			string path = Path.Combine(studio.ScriptFolder, "Notes.txt");
			var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

			prompt.Answer = _ => gate.Task;

			Task<IReadOnlyList<DocumentReviewDecision>> first = review.ReviewAsync(Request("first", path, TenLines.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal)), ReaderOf(studio), CancellationToken.None);
			Task<IReadOnlyList<DocumentReviewDecision>> second = review.ReviewAsync(Request("second", path, TenLines.Replace("line 3\r\n", "THREE\r\n", StringComparison.Ordinal)), ReaderOf(studio), CancellationToken.None);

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
	public void TheWindowListsEveryHunkWithItsLines_AndTheChoiceReachesTheModel() => WpfTestHost.RunAsync(async () =>
	{
		await Task.Yield();

		string oldText = string.Join("\r\n", Enumerable.Range(1, 60).Select(static i => "line " + i)) + "\r\n";
		string newText = oldText.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal).Replace("line 59\r\n", "FIFTY NINE\r\n", StringComparison.Ordinal);
		var model = new AgentChangeModel("Fix two lines", [AgentDocumentChange.Create(DocumentUri.FromLocalPath(Path.Combine(Path.GetTempPath(), "Script.txt")), "Script.txt", oldText, newText, static (line, removed, added) => $"Line {line}: -{removed} +{added}")]);
		var window = new AgentChangeReviewWindow(model, "Review");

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
}
