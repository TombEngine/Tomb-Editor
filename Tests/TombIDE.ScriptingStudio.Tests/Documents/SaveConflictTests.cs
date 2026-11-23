using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// A save that finds the file changed by another program (phase 5 review finding 3): the question offers Overwrite (as WinForms wrote the file),
/// Reload, Save As and Cancel, never a retry that would meet the same change again, so closing TombIDE can never trap or silently lose the text.
/// </summary>
[TestClass]
public class SaveConflictTests
{
	private const int Overwrite = 0;
	private const int Reload = 1;
	private const int SaveAs = 2;
	private const int Cancel = 3;

	// Notes.txt lies outside the script folder, so the watcher does not settle the change first: this is the conflict a missed event leaves.
	private static async Task<(EditorTab Tab, string Path)> OpenChangedAsync(StudioHarness studio)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		DocumentSession.ViewOf(tab)!.Editor.Document.Insert(0, "typed ");

		await File.WriteAllTextAsync(path, "written by another program\r\n");

		return (tab, path);
	}

	[TestMethod]
	public void Overwrite_WritesTheTextOverTheFile_AsASaveOfTheUser() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(Overwrite);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		(EditorTab tab, string path) = await OpenChangedAsync(studio);
		var saved = new List<DocumentSavedEventArgs>();

		documents.Saved += (_, e) => saved.Add(e);

		Assert.IsTrue(await confirmation.SaveUntilDoneAsync(documents, tab.DocumentUri, CancellationToken.None));

		Assert.AreEqual("typed some notes\r\n", File.ReadAllText(path));
		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual(DocumentSaveOrigin.User, saved.Single().Origin);

		Assert.AreEqual(1, messages.Questions.Count);
		StringAssert.Contains(messages.Questions[0].Message, "Notes.txt");
		CollectionAssert.AreEqual(new[] { "Overwrite file", "Reload from disk", "Save As...", "Cancel" }, messages.Questions[0].CustomButtons!.ToArray(), "No retry: it would meet the same change.");
	});

	[TestMethod]
	public void Reload_DropsTheText_AndAnnouncesItSoItsDraftGoes() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(Reload);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		(EditorTab tab, string path) = await OpenChangedAsync(studio);
		var dropped = new List<DocumentDroppedEventArgs>();

		documents.TextDropped += (_, e) => dropped.Add(e);

		Assert.IsTrue(await confirmation.SaveUntilDoneAsync(documents, tab.DocumentUri, CancellationToken.None), "Nothing is unsaved any more, so TombIDE can close.");

		Assert.AreEqual("written by another program\r\n", File.ReadAllText(path));
		Assert.AreEqual("written by another program\r\n", DocumentSession.ViewOf(tab)!.Editor.Text);
		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual(1, dropped.Count);
	});

	[TestMethod]
	public void SaveAs_WritesTheTextToAnotherFile_AndLeavesTheChangedFileAlone() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();
		var dialogs = new FakeDialogs();

		messages.EnqueueChoice(SaveAs);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services =>
		{
			services.AddSingleton<IMessageBoxService>(messages);
			services.AddSingleton<IFileDialogs>(dialogs);
		});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		(EditorTab tab, string path) = await OpenChangedAsync(studio);
		string copy = Path.Combine(studio.Root, "Mine.txt");

		dialogs.SavePath = copy;

		Assert.IsTrue(await confirmation.SaveUntilDoneAsync(documents, tab.DocumentUri, CancellationToken.None));

		Assert.AreEqual("typed some notes\r\n", File.ReadAllText(copy));
		Assert.AreEqual("written by another program\r\n", File.ReadAllText(path), "The change of the other program stays.");
		Assert.AreEqual(0, documents.GetModifiedDocuments().Count);
	});

	[TestMethod]
	public void ACancelledSaveAsDialog_AsksAgain_AndCancelKeepsEverything() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();
		var dialogs = new FakeDialogs();

		messages.EnqueueChoice(SaveAs, Cancel);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services =>
		{
			services.AddSingleton<IMessageBoxService>(messages);
			services.AddSingleton<IFileDialogs>(dialogs);
		});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		(EditorTab tab, string path) = await OpenChangedAsync(studio);

		// The dialog returns no path: the user cancelled it.
		Assert.IsFalse(await confirmation.SaveUntilDoneAsync(documents, tab.DocumentUri, CancellationToken.None));

		Assert.AreEqual(2, messages.Questions.Count, "The question comes back, so the user always has a way out.");
		Assert.AreEqual("written by another program\r\n", File.ReadAllText(path));
		Assert.IsTrue(documents.IsModified(tab.DocumentUri), "The typed text is still there.");
		Assert.AreEqual("typed some notes\r\n", DocumentSession.ViewOf(tab)!.Editor.Text);
	});

	[TestMethod]
	public void Cancel_KeepsTheTextAndTheFile_AndAClosedQuestionCountsAsCancel() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(Cancel);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		(EditorTab tab, string path) = await OpenChangedAsync(studio);

		Assert.IsFalse(await confirmation.SaveUntilDoneAsync(documents, tab.DocumentUri, CancellationToken.None));

		Assert.AreEqual("written by another program\r\n", File.ReadAllText(path));
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.AreEqual(1, messages.Questions.Count);
		Assert.IsTrue(messages.Questions[0].CustomButtons!.Last() == "Cancel", "Cancel is the last button, which is the default and the answer of Escape.");
	});

	[TestMethod]
	public void TheExit_OffersTheSameQuestion_SoCloseNeverTrapsTheUser() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);

		messages.EnqueueChoice(Overwrite);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		(EditorTab _, string path) = await OpenChangedAsync(studio);

		// "Save the changes?" Yes, then the file turns out to have changed: the user decides, and the exit goes on.
		Assert.IsTrue(await confirmation.ConfirmAllAsync(documents, CancellationToken.None));

		Assert.AreEqual("typed some notes\r\n", File.ReadAllText(path));
		Assert.AreEqual(0, documents.GetModifiedDocuments().Count);
	});

	[TestMethod]
	public void TheTabClose_OffersTheSameQuestion() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);

		messages.EnqueueChoice(Reload);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		(EditorTab tab, string path) = await OpenChangedAsync(studio);

		Assert.AreEqual(EditorTabCloseDecision.Close, await confirmation.ConfirmAsync(documents, tab, CancellationToken.None));
		Assert.AreEqual("written by another program\r\n", File.ReadAllText(path));
	});

	[TestMethod]
	public void AFileThatChangedAgainBeforeTheOverwrite_IsAskedAboutAgain_AndNeverOverwritten() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();
		string? path = null;

		// The first answer is Overwrite; before it is carried out, the other program writes the file once more. The question comes back, and Cancel ends it.
		messages.EnqueueChoice(Overwrite, Cancel);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(new ChangingMessageBox(messages, () => File.WriteAllText(path!, "changed a second time, and longer\r\n"))));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		(EditorTab tab, string notesPath) = await OpenChangedAsync(studio);

		path = notesPath;

		Assert.IsFalse(await confirmation.SaveUntilDoneAsync(documents, tab.DocumentUri, CancellationToken.None));

		Assert.AreEqual("changed a second time, and longer\r\n", File.ReadAllText(path), "A file that changed since the user looked is not overwritten.");
		Assert.AreEqual(2, messages.Questions.Count);
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
	});

	// Runs an action when the first question is asked, so the file changes between the conflict and the user's answer.
	private sealed class ChangingMessageBox(ScriptedMessageBox inner, Action onFirstQuestion) : IMessageBoxService
	{
		private bool _changed;

		public Task<MessageBoxOutcome> ShowAsync(string message, string? caption = null, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None, CancellationToken cancellationToken = default)
			=> inner.ShowAsync(message, caption, buttons, icon, defaultButton, cancellationToken);

		public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
			where TOutcome : struct
		{
			if (!_changed)
			{
				_changed = true;
				onFirstQuestion();
			}

			return inner.ShowAsync(message, caption, icon, buttons, cancellationToken);
		}

		public Task<MessageBoxPromptResult> PromptAsync(string message, string? caption = null, MessageBoxPromptOptions? prompt = null, MessageBoxIcon icon = MessageBoxIcon.Question, CancellationToken cancellationToken = default)
			=> inner.PromptAsync(message, caption, prompt, icon, cancellationToken);
	}

	private sealed class FakeDialogs : IFileDialogs
	{
		public string? SavePath { get; set; }

		public string? ChooseFileToOpen(string initialFolder, string title)
			=> null;

		public string? ChooseSavePath(string initialFolder, string suggestedName, string title)
			=> SavePath;
	}
}
