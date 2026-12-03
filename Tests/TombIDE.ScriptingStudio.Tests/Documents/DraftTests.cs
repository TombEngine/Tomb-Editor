using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The drafts and the autosave (plan T36, T46): unsaved text survives a crash and comes back silently as unsaved text; saving or dropping it removes
/// the draft; the autosaver is off by default, saves as Autosave when on, and never writes over a file that changed.
/// </summary>
[TestClass]
public class DraftTests
{
	private const string Original = "some notes\r\n";

	private static string[] DraftFiles(StudioHarness studio)
		=> Directory.Exists(studio.DraftsFolder) ? Directory.GetFiles(studio.DraftsFolder, "*", SearchOption.AllDirectories) : [];

	private static string[] DraftFiles(string draftsFolder)
		=> Directory.Exists(draftsFolder) ? Directory.GetFiles(draftsFolder, "*", SearchOption.AllDirectories) : [];

	private static async Task<EditorTab> TypeInNotesAsync(StudioHarness studio, string text = "typed ")
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, text);

		return tab;
	}

	// The panes write their state files at the same time: a file that is being written reads as empty text, not as a failure.
	private static string ReadShared(string path)
	{
		try
		{
			using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			using var reader = new StreamReader(stream);

			return reader.ReadToEnd();
		}
		catch (IOException)
		{
			return string.Empty;
		}
	}

	[TestMethod]
	public void AnUnsavedDocument_GetsADraftInTheUserDataOnceTheTypingPaused() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		Assert.AreEqual(0, DraftFiles(studio).Length, "A clean document has no draft.");

		_ = await TypeInNotesAsync(studio);

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(studio).Length == 1, "the draft is written");

		// The draft is private text: it never lives in the project (the .tide folder travels in an archive).
		Assert.IsFalse(Directory.Exists(Path.Combine(studio.Root, ".tide", "drafts")));
		Assert.IsFalse(DraftFiles(Path.Combine(studio.Root, ".tide")).Any(static file => ReadShared(file).Contains("typed ", StringComparison.Ordinal)), "No file of the state folder holds the typed text (the state files of the panes live there, a draft does not).");
		StringAssert.Contains(File.ReadAllText(DraftFiles(studio)[0]), "typed ");
	});

	[TestMethod]
	public void ACrash_LeavesTheDraft_AndTheNextStartRestoresItDirtyWithNoPrompt() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();

		_ = await TypeInNotesAsync(first, "typed before the crash ");

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(first).Length == 1, "the draft is written");

		string root = await first.CrashAsync();

		Assert.AreEqual(Original, File.ReadAllText(Path.Combine(root, "Notes.txt")), "The crash saved nothing.");

		// A question would fail the test: the restore is silent.
		var messages = new ScriptedMessageBox();

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root, configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = second.Services.GetRequiredService<DocumentSession>();
		EditorTab notes = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Notes.txt");

		Assert.IsTrue(documents.IsModified(notes.DocumentUri), "The draft opens as unsaved text.");
		Assert.AreEqual("typed before the crash " + Original, DocumentSession.GetView(notes)!.Editor.Text);
		Assert.AreEqual(Original, File.ReadAllText(Path.Combine(root, "Notes.txt")), "Restoring writes no file.");
		Assert.AreEqual(0, messages.Questions.Count);
	});

	[TestMethod]
	public void ADraftRestoredIntoAnAsciiGameScript_IsSavedAsWindows1252_NotAsUtf8() => WpfTestHost.RunAsync(async () =>
	{
		// Review of phase 8, finding 14: the draft path takes the selector of the shared open options; without it the accent is written as the two bytes of UTF-8.
		StudioHarness first = await StudioHarness.StartAsync(seed: static studio => File.WriteAllBytes(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n"u8.ToArray()));

		string path = Path.Combine(first.ScriptFolder, "Script.txt");
		var firstDocuments = first.Services.GetRequiredService<DocumentSession>();

		EditorTab opened = (await firstDocuments.OpenAsync(path))!;

		var view = DocumentSession.GetView(opened)!;

		view.Editor.Document.Insert(view.Editor.Document.TextLength, "é");

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(first).Length == 1, "the draft is written");

		string root = await first.CrashAsync();

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		var documents = second.Services.GetRequiredService<DocumentSession>();
		EditorTab english = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Script.txt");

		Assert.IsTrue(documents.IsModified(english.DocumentUri), "The draft opens as unsaved text.");
		Assert.IsTrue((await documents.SaveAsync(english.DocumentUri)).Succeeded);

		byte[] bytes = File.ReadAllBytes(path);

		Assert.AreEqual(0xE9, bytes[^1], "The accent is the single byte of the game, not the two bytes of UTF-8.");
		Assert.IsFalse(bytes.Contains((byte)0xC3), "No UTF-8 lead byte.");
	});

	[TestMethod]
	public void ARestoreOpensTheTabEvenWhenTheSessionDidNotKeepIt() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();

		_ = await TypeInNotesAsync(first);

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(first).Length == 1, "the draft is written");

		// The session file was never written (the crash came before its first debounced save), so only the draft knows the file.
		string root = await first.CrashAsync();
		string tabsFile = Path.Combine(root, ".tide", "state", "tabs.json");

		if (File.Exists(tabsFile))
			File.Delete(tabsFile);

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		var documents = second.Services.GetRequiredService<DocumentSession>();

		Assert.IsTrue(documents.Layout.Groups.SelectMany(static group => group.Tabs).Any(static tab => DocumentSession.GetTitle(tab) == "Notes.txt"));
		Assert.AreEqual(1, documents.GetModifiedDocuments().Count);
	});

	[TestMethod]
	public void SavingTheDocument_RemovesTheDraft() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		EditorTab tab = await TypeInNotesAsync(studio);

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(studio).Length == 1, "the draft is written");

		Assert.IsTrue((await studio.Services.GetRequiredService<DocumentSession>().SaveAsync(tab.DocumentUri)).Succeeded);

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(studio).Length == 0, "the draft is removed after the save");
	});

	[TestMethod]
	public void DroppingTheText_RemovesTheDraftSoItDoesNotComeBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		EditorTab tab = await TypeInNotesAsync(studio);
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(studio).Length == 1, "the draft is written");

		Assert.IsTrue(await documents.DiscardAsync(tab.DocumentUri));

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(studio).Length == 0, "the draft is removed after the revert");
	});

	[TestMethod]
	public void AnswerNoAtTheExit_DropsTheDraftToo_AndANormalStopKeepsTheDraftOfUndecidedText() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		StudioHarness first = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		_ = await TypeInNotesAsync(first);

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(first).Length == 1, "the draft is written");

		Assert.IsTrue(await first.Services.GetRequiredService<StudioCloseCoordinator>().CanCloseAsync(CancellationToken.None));
		await WpfTestHost.WaitUntilAsync(() => DraftFiles(first).Length == 0, "the draft of the dropped text is removed");

		// Text the user did not decide about (a stop that came without the question) keeps its draft.
		var documents = first.Services.GetRequiredService<DocumentSession>();

		DocumentSession.GetView(documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Notes.txt"))!.Editor.Document.Insert(0, "undecided ");

		string root = await first.StopAsync();

		Assert.AreEqual(1, DraftFiles(Path.Combine(root, "user", "drafts")).Length, "The stop wrote the pending draft and kept it.");

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		Assert.AreEqual(1, second.Services.GetRequiredService<DocumentSession>().GetModifiedDocuments().Count);
	});

	[DataTestMethod]
	[DataRow(0, true)]
	[DataRow(1, false)]
	public void ADraftOverAFileThatChangedOnDisk_OpensDirty_AndTheUserDecidesWhichTextWins(int button, bool keepsTheDraft) => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();

		_ = await TypeInNotesAsync(first, "mine ");

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(first).Length == 1, "the draft is written");

		string root = await first.CrashAsync();
		string notesPath = Path.Combine(root, "Notes.txt");

		await File.WriteAllTextAsync(notesPath, "changed by another program\r\n");

		// The file changed while the studio was closed, and the store read the changed file when the draft was applied: no conflict is recorded, so the
		// restore asks, and saving the restored text can never overwrite the other change without a word.
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(button);

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root, configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = second.Services.GetRequiredService<DocumentSession>();
		EditorTab notes = documents.Layout.Groups.SelectMany(static group => group.Tabs).Single(static tab => DocumentSession.GetTitle(tab) == "Notes.txt");
		var view = DocumentSession.GetView(notes)!;

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the question about the restored draft");
		StringAssert.Contains(messages.Questions[0].Message, "Notes.txt");
		CollectionAssert.AreEqual(new[] { "Keep my version", "Reload from disk" }, messages.Questions[0].CustomButtons!.ToArray());

		if (keepsTheDraft)
		{
			// The question was answered with Keep my version: the flow of the question is over (its end is the signal, not a delay).
			await WpfTestHost.WaitUntilAsync(() => second.Services.GetRequiredService<DocumentReloadService>().RestoredDraftQuestionsOpen == 0, "the question about the restored draft is settled");

			Assert.IsTrue(documents.IsModified(notes.DocumentUri));
			Assert.AreEqual("mine " + Original, view.Editor.Text, "The typed text is back; nothing was lost.");
		}
		else
		{
			await WpfTestHost.WaitUntilAsync(() => view.Editor.Text == "changed by another program\r\n", "the file is shown again");

			Assert.IsFalse(documents.IsModified(notes.DocumentUri));
			await WpfTestHost.WaitUntilAsync(() => DraftFiles(second).Length == 0, "the dropped text has no draft");
		}

		Assert.AreEqual("changed by another program\r\n", File.ReadAllText(notesPath), "Nothing was written.");
	});

	[TestMethod]
	public void ADraftThatEqualsTheFile_IsStaleAndGoes() => WpfTestHost.RunAsync(async () =>
	{
		StudioHarness first = await StudioHarness.StartAsync();

		_ = await TypeInNotesAsync(first, "saved elsewhere ");

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(first).Length == 1, "the draft is written");

		string root = await first.CrashAsync();

		// A crash between a save and the deletion of its draft leaves a draft that the file already holds.
		await File.WriteAllTextAsync(Path.Combine(root, "Notes.txt"), "saved elsewhere " + Original);

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		await WpfTestHost.WaitUntilAsync(() => DraftFiles(second).Length == 0, "the stale draft is deleted");
		Assert.AreEqual(0, second.Services.GetRequiredService<DocumentSession>().GetModifiedDocuments().Count);
	});

	[TestMethod]
	public void TheDraftsOfTwoProjectsLiveInTwoFolders() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness one = await StudioHarness.StartAsync();
		await using StudioHarness two = await StudioHarness.StartAsync();

		string folderOne = one.Services.GetRequiredService<DocumentDraftService>().Folder!;
		string folderTwo = two.Services.GetRequiredService<DocumentDraftService>().Folder!;

		Assert.AreNotEqual(folderOne, folderTwo);
		StringAssert.StartsWith(folderOne, one.DraftsFolder, StringComparison.OrdinalIgnoreCase);
	});

	[TestMethod]
	public void AutosaveIsOffByDefault_AndSavesAsAutosaveWhenTurnedOn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var settings = studio.Services.GetRequiredService<ISettings>();
		var autosave = studio.Services.GetRequiredService<DocumentAutosaveService>();
		string notesPath = Path.Combine(studio.Root, "Notes.txt");

		Assert.IsFalse(settings.Get(StudioSettings.DocumentsAutoSave));
		Assert.IsFalse(autosave.IsRunning);

		EditorTab tab = await TypeInNotesAsync(studio, "first ");

		// With the setting off there is no autosaver at all (asserted above), so nothing can write the file; the draft of the typing is the signal that
		// the typing went through the pipeline that an autosaver would have hooked.
		await WpfTestHost.WaitUntilAsync(() => DraftFiles(studio).Length == 1, "the typing reached the drafts");
		WpfTestHost.Flush();

		Assert.IsFalse(autosave.IsRunning);
		Assert.AreEqual(Original, File.ReadAllText(notesPath), "Autosave is off: the file is not written unasked.");
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));

		var saved = new List<DocumentSavedEventArgs>();
		documents.Saved += (_, e) => saved.Add(e);

		_ = await settings.SetAsync(StudioSettings.DocumentsAutoSave, true);

		await WpfTestHost.WaitUntilAsync(() => autosave.IsRunning, "the autosaver starts when the setting turns on");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "second ");

		await WpfTestHost.WaitUntilAsync(() => File.ReadAllText(notesPath).StartsWith("second first ", StringComparison.Ordinal), "the autosaver writes the file");
		await WpfTestHost.WaitUntilAsync(() => saved.Count > 0, "the save is announced");

		Assert.IsTrue(saved.All(static save => save.Origin == DocumentSaveOrigin.Autosave), "An autosave is never announced as a save of the user.");
		Assert.IsFalse(documents.IsModified(tab.DocumentUri));

		_ = await settings.SetAsync(StudioSettings.DocumentsAutoSave, false);

		await WpfTestHost.WaitUntilAsync(() => !autosave.IsRunning, "the autosaver stops when the setting turns off");
	});

	[TestMethod]
	public void TheAutosaverLeavesAFileThatChangedOnDiskAlone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var settings = studio.Services.GetRequiredService<ISettings>();
		string notesPath = Path.Combine(studio.Root, "Notes.txt");

		_ = await settings.SetAsync(StudioSettings.DocumentsAutoSave, true);
		await WpfTestHost.WaitUntilAsync(() => studio.Services.GetRequiredService<DocumentAutosaveService>().IsRunning, "the autosaver starts");

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(notesPath))!;

		await File.WriteAllTextAsync(notesPath, "another program wrote this\r\n");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "mine ");

		// The autosaver ran its pass over the document and left it (the pass is the signal, not a delay).
		var autosave = studio.Services.GetRequiredService<DocumentAutosaveService>();

		await WpfTestHost.WaitUntilAsync(() => autosave.LastPass is not null, "the autosaver ran a pass", 20000);
		WpfTestHost.Flush();

		Assert.AreEqual(0, autosave.LastPass!.Result.Saved.Count);
		Assert.AreEqual("another program wrote this\r\n", File.ReadAllText(notesPath), "The file wins a conflict: the autosaver never writes over it.");
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
	});
}
