using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Undo;
using System.IO;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The documents core: the undo histories of the editors, the one workspace edit applier, the save origins, and the
/// questions about unsaved text.
/// </summary>
[TestClass]
public class DocumentsCoreTests
{
	private static WorkspaceEdit Replace(params (DocumentUri Document, int Length, string Text)[] edits)
		=> new([.. edits.Select(static edit => new TextDocumentEdit(edit.Document, [new TextEdit(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, edit.Length)), edit.Text)]))]);

	[TestMethod]
	public void TheUndoOfAnEditor_GoesThroughTheHistoryOfItsDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;
		var view = DocumentSession.GetView(tab)!;

		Assert.IsTrue(documents.Undo.TryGetHistory(tab.DocumentUri, out UndoHistory? history), "Opening a tab gives its document a history.");

		view.Editor.Document.Insert(0, "typed ");
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));

		// The gesture of the editor (a key, a menu item) reaches the history; the run completes after the call returns.
		view.Editor.Undo();

		await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == "some notes\r\n", "the typing is undone");
		Assert.IsNotNull(history);
	});

	[TestMethod]
	public void AnEditOverAnOpenAndAClosedFile_IsOneUndoStepAndWritesTheClosedFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string scriptPath = Path.Combine(studio.ScriptFolder, "Script.txt");
		string closedPath = Path.Combine(studio.Root, "Notes.txt");
		DocumentUri script = DocumentUri.FromLocalPath(scriptPath);
		DocumentUri closed = DocumentUri.FromLocalPath(closedPath);

		var saved = new List<DocumentSavedEventArgs>();
		documents.Saved += (_, e) => saved.Add(e);

		var openView = DocumentSession.GetView(documents.Layout.FindTab(script))!;

		DocumentEditResult result = await documents.ApplyEditAsync(Replace((script, 1, "<"), (closed, 4, "SOME")), "Rename");

		Assert.IsTrue(result.Succeeded, result.Failure);
		Assert.AreEqual(2, result.ChangedDocuments);

		// The open document keeps its change unsaved; the closed one was written, and is not kept in the store.
		Assert.IsTrue(openView.Editor.Text.StartsWith("<Language]", StringComparison.Ordinal));
		Assert.IsTrue(documents.IsModified(script));
		Assert.AreEqual("SOME notes\r\n", File.ReadAllText(closedPath));
		Assert.IsFalse(documents.Store.TryGetSnapshot(closed, out _), "A document nobody shows is released after the apply wrote it.");

		DocumentSavedEventArgs automation = saved.Single();

		Assert.AreEqual(DocumentSaveOrigin.Automation, automation.Origin);
		Assert.IsTrue(documents.IdentityPolicy.Comparer.Equals(closed, automation.DocumentUri));

		// One undo step reverts both files.
		UndoResult undone = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(script));

		Assert.AreEqual(UndoOutcome.Applied, undone.Outcome, undone.ToString());
		await WpfTestHost.WaitUntilAsync(() => openView.Editor.Text.StartsWith("[Language]", StringComparison.Ordinal), "the open document is restored");
		await WpfTestHost.WaitUntilAsync(() => File.ReadAllText(closedPath) == "some notes\r\n", "the closed file is written back");
	});

	[TestMethod]
	public void TheUndoOfTheCreationOfAFile_ClosesItsTab_SoThatNoTypingIsLostInIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(configure: static services => services.AddSingleton<IRecycleBin, DeletingBin>());

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "Made.txt");
		DocumentUri made = DocumentUri.FromLocalPath(path);
		int tabs = documents.Layout.Groups.Sum(static group => group.Tabs.Count);

		_ = await studio.Services.GetRequiredService<AgentDocumentWriter>().CreateAsync(path, "One door\r\n", "Create Made.txt", CancellationToken.None);

		Assert.AreEqual(1, documents.Layout.FindTabs(made).Count);

		UndoResult undone = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(made));

		Assert.AreEqual(UndoOutcome.Applied, undone.Outcome, undone.ToString());
		Assert.IsFalse(File.Exists(path));
		await WpfTestHost.WaitUntilAsync(() => documents.Layout.FindTabs(made).Count == 0, "the tab of the file that is gone closes");
		Assert.AreEqual(tabs, documents.Layout.Groups.Sum(static group => group.Tabs.Count), "The other tabs stay.");

		// The same file again is a new document with a tab that works.
		_ = await studio.Services.GetRequiredService<AgentDocumentWriter>().CreateAsync(path, "Two doors\r\n", "Create Made.txt", CancellationToken.None);

		var view = DocumentSession.GetView(documents.Layout.FindTab(made))!;

		view.Editor.Document.Insert(0, "My ");
		await WpfTestHost.WaitUntilAsync(() => documents.IsModified(made), "typing marks the document as unsaved");
	});

	[TestMethod]
	public void AClosedAsciiGameScript_ThatGetsAnAccent_IsWrittenAsWindows1252_NotAsUtf8() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio => File.WriteAllBytes(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nCafe\r\n"u8.ToArray()));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "English.txt");
		var edit = new WorkspaceEdit([new TextDocumentEdit(DocumentUri.FromLocalPath(path), [new TextEdit(new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 4)), "Caf\u00E9")])]);

		DocumentEditResult result = await documents.ApplyEditAsync(edit);

		Assert.IsTrue(result.Succeeded, result.Failure);
		CollectionAssert.AreEqual(new byte[] { 0x43, 0x61, 0x66, 0xE9, 0x0D, 0x0A }, File.ReadAllBytes(path)[11..], "The accent is the single byte of the game, not the two bytes of UTF-8.");
		Assert.IsFalse(documents.Store.TryGetSnapshot(DocumentUri.FromLocalPath(path), out _), "The file that was opened for the edit is released again.");
	});

	[TestMethod]
	public void AClosedAsciiGameScript_ThatGetsACharacterWindows1252CannotStore_IsLeftAsItWas_AndNotTrackedAsUnsaved() => WpfTestHost.RunAsync(async () =>
	{
		// The document that the apply opened and could not save stayed tracked and dirty, with no tab.
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio => File.WriteAllBytes(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nCafe\r\n"u8.ToArray()));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "English.txt");
		byte[] before = File.ReadAllBytes(path);
		var edit = new WorkspaceEdit([new TextDocumentEdit(DocumentUri.FromLocalPath(path), [new TextEdit(new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 4)), "Caf\u0142")])]);

		DocumentEditResult result = await documents.ApplyEditAsync(edit);

		Assert.IsFalse(result.Succeeded, "A character that the file cannot store is a failed edit.");
		StringAssert.Contains(result.Failure, "English.txt (", "The failure names the reason of the save, not only the file: " + result.Failure);
		CollectionAssert.AreEqual(before, File.ReadAllBytes(path), "The file is never changed on the way.");
		Assert.IsFalse(documents.Store.TryGetSnapshot(DocumentUri.FromLocalPath(path), out _), "No invisible document with unsaved text is left behind.");
	});

	[TestMethod]
	public void AnEditThatNamesAMissingFile_ChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		DocumentUri script = DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Script.txt"));
		DocumentUri missing = DocumentUri.FromLocalPath(Path.Combine(studio.Root, "Nowhere.txt"));

		DocumentEditResult result = await documents.ApplyEditAsync(Replace((script, 1, "<"), (missing, 0, "x")));

		Assert.IsFalse(result.Succeeded);
		Assert.IsNotNull(result.Failure);
		Assert.IsFalse(File.Exists(Path.Combine(studio.Root, "Nowhere.txt")), "A save never brings a file into existence.");
		Assert.IsFalse(documents.IsModified(script), "An edit with an issue changes no document.");
	});

	[TestMethod]
	public void AnEditThatWantsConfirmation_AsksAndAnswerNoChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No, MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		DocumentUri script = DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Script.txt"));

		var annotated = new WorkspaceEdit(
		[
			new TextDocumentEdit(script, [new TextEdit(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 1)), "<") { Annotation = new ChangeAnnotation("Rename") { NeedsConfirmation = true, Description = "Renames a level" } }])
		]);

		DocumentEditResult declined = await documents.ApplyEditAsync(annotated);

		Assert.IsFalse(declined.Succeeded);
		Assert.IsFalse(documents.IsModified(script));
		Assert.AreEqual(1, messages.Questions.Count);
		StringAssert.Contains(messages.Questions[0].Message, "Rename");

		DocumentEditResult accepted = await documents.ApplyEditAsync(annotated);

		Assert.IsTrue(accepted.Succeeded, accepted.Failure);
		Assert.IsTrue(documents.IsModified(script));
	});

	[TestMethod]
	public void TheRequestSink_AppliesThroughTheSessionAndFailsVisibly() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var sink = studio.Services.GetRequiredService<IWorkspaceEditSink>();
		string closedPath = Path.Combine(studio.Root, "Notes.txt");
		DocumentUri closed = DocumentUri.FromLocalPath(closedPath);

		Assert.IsInstanceOfType(sink, typeof(DocumentEditSink));

		await sink.ApplyAsync(Replace((closed, 4, "SOME")), "Rename", CancellationToken.None);

		Assert.AreEqual("SOME notes\r\n", File.ReadAllText(closedPath));

		DocumentUri missing = DocumentUri.FromLocalPath(Path.Combine(studio.Root, "Nowhere.txt"));

		await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => sink.ApplyAsync(Replace((missing, 0, "x")), "Rename", CancellationToken.None));
	});

	[TestMethod]
	public void TheRequestSink_SavesAnOpenCleanFile_AndKeepsTheUnsavedTextOfAnOpenDirtyFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var sink = studio.Services.GetRequiredService<IWorkspaceEditSink>();
		string cleanPath = Path.Combine(studio.Root, "Notes.txt");
		EditorTab clean = (await documents.OpenAsync(cleanPath))!;
		DocumentUri script = DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Script.txt"));
		var saved = new List<DocumentSavedEventArgs>();

		documents.Saved += (_, e) => saved.Add(e);

		// The script has unsaved text of the user; the notes are open and clean.
		DocumentSession.GetView(documents.Layout.FindTab(script))!.Editor.Document.Insert(0, "mine ");

		await sink.ApplyAsync(Replace((clean.DocumentUri, 4, "SOME"), (script, 0, "x")), "Rename", CancellationToken.None);

		Assert.AreEqual("SOME notes\r\n", File.ReadAllText(cleanPath), "An open file that was clean is saved, as WinForms saved it.");
		Assert.IsFalse(documents.IsModified(clean.DocumentUri), "The tab is clean again, not left dirty by the automation.");
		Assert.AreEqual("SOME notes\r\n", DocumentSession.GetView(clean)!.Editor.Text);

		Assert.IsTrue(documents.IsModified(script), "The user's unsaved text is never written by an automation.");

		DocumentSavedEventArgs only = saved.Single();

		Assert.AreEqual(DocumentSaveOrigin.Automation, only.Origin, "An automation save never triggers build on save.");
		Assert.IsTrue(documents.IdentityPolicy.Comparer.Equals(clean.DocumentUri, only.DocumentUri));
	});

	[TestMethod]
	public void AnEditOfTheUser_KeepsAnOpenCleanFileUnsaved() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		// A code action or a rename the user asked for in the editor: the user who sees the tab decides whether to save.
		DocumentEditResult result = await documents.ApplyEditAsync(Replace((tab.DocumentUri, 4, "SOME")));

		Assert.IsTrue(result.Succeeded, result.Failure);
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual("some notes\r\n", File.ReadAllText(path));
	});

	[TestMethod]
	public void ASaveOfTheUser_RaisesSavedWithItsOriginAndACleanDocumentRaisesNone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;
		var saved = new List<DocumentSavedEventArgs>();

		documents.Saved += (_, e) => saved.Add(e);

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");

		Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);
		Assert.AreEqual(DocumentSaveOrigin.User, saved.Single().Origin);

		// Nothing is unsaved now: the save writes nothing and says nothing.
		Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri, DocumentSaveOrigin.Autosave)).Succeeded);
		Assert.AreEqual(1, saved.Count);
	});

	private static async Task<(StudioHarness Studio, ScriptedMessageBox Messages, DocumentSession Documents, EditorTab Tab)> StartWithATypedLineAsync(int choice)
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(choice);

		StudioHarness studio = await StudioHarness.StartAsync(
			seed: static harness => File.WriteAllText(Path.Combine(harness.ScriptFolder, "Overlap.txt"), "one\r\ntwo\r\nthree\r\n"),
			configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Overlap.txt")))!;
		var editor = DocumentSession.GetView(tab)!.Editor;

		// The user types over the second line, and the view holds that as pending text.
		editor.Document.Replace(editor.Document.GetLineByNumber(2).Offset, 3, "mine");

		return (studio, messages, documents, tab);
	}

	// Another writer changes the same line in the store, and the publication of the typing meets it: the view moves onto the other text with pending typing, which overlaps.
	private static async Task MakeAnotherWriterChangeTheLineAsync(DocumentSession documents, EditorTab tab)
	{
		Assert.IsTrue(documents.Store.TryGetSnapshot(tab.DocumentUri, out DocumentSnapshot? current));

		DocumentMutationResult replaced = documents.Store.Replace(new DocumentReplaceRequest(current.Identity, "one\r\nTHEIRS\r\nthree\r\n", current.FileFormat));

		Assert.IsTrue(replaced.Applied);

		_ = await documents.Coordinator.PublishPendingEditsAsync(tab.DocumentUri);
	}

	[TestMethod]
	public void TypingThatOverlapsAnotherWritersChange_AsksWhichTextWins_AndUseTheOtherVersionTakesTheirLine() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedMessageBox messages, DocumentSession documents, EditorTab tab) = await StartWithATypedLineAsync(choice: 1);

		await using (studio)
		{
			await MakeAnotherWriterChangeTheLineAsync(documents, tab);

			var view = DocumentSession.GetView(tab)!;

			Assert.IsTrue(view.DocumentView.HasConflict, "The view holds its typing back.");

			await WpfTestHost.WaitUntilAsync(() => !view.DocumentView.HasConflict, "the user's answer ends the conflict");

			Assert.AreEqual(1, messages.Questions.Count);
			StringAssert.Contains(messages.Questions[0].Message, "Overlap.txt");
			CollectionAssert.AreEqual(new[] { "Keep my version", "Use the other version", "Decide later" }, messages.Questions[0].CustomButtons!.ToArray());
			Assert.AreEqual("one\r\nTHEIRS\r\nthree\r\n", view.Editor.Text);
		}
	});

	[TestMethod]
	public void TypingThatOverlapsAnotherWritersChange_KeepMyVersionKeepsTheTypedLine_AndTheSaveWritesIt() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedMessageBox messages, DocumentSession documents, EditorTab tab) = await StartWithATypedLineAsync(choice: 0);

		await using (studio)
		{
			await MakeAnotherWriterChangeTheLineAsync(documents, tab);

			var view = DocumentSession.GetView(tab)!;

			await WpfTestHost.WaitUntilAsync(() => !view.DocumentView.HasConflict, "the user's answer ends the conflict");

			Assert.AreEqual("one\r\nmine\r\nthree\r\n", view.Editor.Text);
			Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);
			Assert.AreEqual("one\r\nmine\r\nthree\r\n", File.ReadAllText(Path.Combine(studio.ScriptFolder, "Overlap.txt")));
		}
	});

	[TestMethod]
	public void ASaveOfTheUser_AsksAgainAboutAConflictThatWasPutOff() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedMessageBox messages, DocumentSession documents, EditorTab tab) = await StartWithATypedLineAsync(choice: 2);

		await using (studio)
		{
			await MakeAnotherWriterChangeTheLineAsync(documents, tab);

			var view = DocumentSession.GetView(tab)!;

			await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the first question");

			Assert.IsTrue(view.DocumentView.HasConflict, "Decide later leaves the conflict.");

			messages.EnqueueChoice(0);

			Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded, "The save asks, takes the answer and writes the text.");
			Assert.AreEqual(2, messages.Questions.Count);
			Assert.IsFalse(view.DocumentView.HasConflict);
		}
	});

	[TestMethod]
	public void ASaveAsOfTheUser_AsksAgainAboutAConflictThatWasPutOff() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedMessageBox messages, DocumentSession documents, EditorTab tab) = await StartWithATypedLineAsync(choice: 2);

		await using (studio)
		{
			await MakeAnotherWriterChangeTheLineAsync(documents, tab);

			var view = DocumentSession.GetView(tab)!;

			await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the first question");

			Assert.IsTrue(view.DocumentView.HasConflict, "Decide later leaves the conflict.");

			messages.EnqueueChoice(0);

			string copy = Path.Combine(studio.ScriptFolder, "OverlapCopy.txt");

			Assert.IsTrue((await documents.SaveAsAsync(tab.DocumentUri, copy)).Succeeded, "Save As asks, takes the answer and writes the text.");
			Assert.AreEqual(2, messages.Questions.Count);
			Assert.IsFalse(view.DocumentView.HasConflict);
			Assert.AreEqual("one\r\nmine\r\nthree\r\n", File.ReadAllText(copy));
		}
	});

	[TestMethod]
	public void ASaveWithEncodingOfTheUser_AsksAgainAboutAConflictThatWasPutOff() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, ScriptedMessageBox messages, DocumentSession documents, EditorTab tab) = await StartWithATypedLineAsync(choice: 2);

		await using (studio)
		{
			await MakeAnotherWriterChangeTheLineAsync(documents, tab);

			var view = DocumentSession.GetView(tab)!;

			await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the first question");

			Assert.IsTrue(view.DocumentView.HasConflict, "Decide later leaves the conflict.");

			messages.EnqueueChoice(0);

			Assert.IsTrue((await documents.SaveWithFormatAsync(tab.DocumentUri, DocumentFormats.Utf8WithBom)).Succeeded, "Save with Encoding asks, takes the answer and writes the text.");
			Assert.AreEqual(2, messages.Questions.Count);
			Assert.IsFalse(view.DocumentView.HasConflict);
			Assert.IsTrue(File.ReadAllText(Path.Combine(studio.ScriptFolder, "Overlap.txt")).Contains("mine", StringComparison.Ordinal));
		}
	});

	[TestMethod]
	public void ASaveWhoseTokenIsCanceled_ThrowsTheCancelAndIsNoEditorThatHoldsTextBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");

		using var canceled = new CancellationTokenSource();

		await canceled.CancelAsync();

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => documents.SaveAsync(tab.DocumentUri, cancellationToken: canceled.Token));
		Assert.IsTrue(documents.IsModified(tab.DocumentUri), "The text is still unsaved.");
	});

	[TestMethod]
	public void ASaveOfAFileThatChangedOnDisk_IsAConflictAndWritesNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");

		await File.WriteAllTextAsync(path, "written by another program\r\n");

		DocumentSessionSaveResult result = await documents.SaveAsync(tab.DocumentUri);

		Assert.AreEqual(DocumentSessionSaveOutcome.Conflict, result.Outcome);
		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual("written by another program\r\n", File.ReadAllText(path));
	});

	// The bin of Windows is not there in every place the tests run.
	private sealed class DeletingBin : IRecycleBin
	{
		public bool CanRecycle(string path)
			=> true;

		public void Move(string path)
			=> File.Delete(path);
	}
}
