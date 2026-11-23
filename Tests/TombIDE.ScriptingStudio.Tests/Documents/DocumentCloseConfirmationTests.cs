using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The multi-document question (plan T40, parity inventory 12): one question per document with unsaved text, asked before anything is saved or
/// dropped, with the tab of the document shown first.
/// </summary>
[TestClass]
public class DocumentCloseConfirmationTests
{
	private const string OriginalNotes = "some notes\r\n";

	[TestMethod]
	public void EveryModifiedDocumentIsAskedOnce_YesSavesAndNoDropsAfterTheLastAnswer() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes, MessageBoxOutcome.No);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		string scriptPath = Path.Combine(studio.ScriptFolder, "Script.txt");
		string notesPath = Path.Combine(studio.Root, "Notes.txt");
		string originalScript = File.ReadAllText(scriptPath);

		EditorTab script = documents.Layout.ActiveTab!;
		EditorTab notes = (await documents.OpenAsync(notesPath))!;

		DocumentSession.ViewOf(script)!.Editor.Document.Insert(0, "saved ");
		DocumentSession.ViewOf(notes)!.Editor.Document.Insert(0, "dropped ");

		bool mayClose = await confirmation.ConfirmAllAsync(documents, CancellationToken.None);

		Assert.IsTrue(mayClose);
		Assert.AreEqual(2, messages.Questions.Count);
		StringAssert.Contains(messages.Questions[0].Message, "Script.txt", "The tabs are asked in layout order.");
		StringAssert.Contains(messages.Questions[1].Message, "Notes.txt");
		Assert.AreEqual(MessageBoxButtons.YesNoCancel, messages.Questions[0].Buttons);

		Assert.AreEqual("saved " + originalScript, File.ReadAllText(scriptPath));
		Assert.AreEqual(OriginalNotes, File.ReadAllText(notesPath), "A dropped document leaves its file alone.");
		Assert.AreEqual(0, documents.GetModifiedDocuments().Count);
		Assert.AreEqual(OriginalNotes, DocumentSession.ViewOf(notes)!.Editor.Text, "The editor shows the file again.");
	});

	[TestMethod]
	public void CancelAtAnyQuestion_ChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes, MessageBoxOutcome.Cancel);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		string scriptPath = Path.Combine(studio.ScriptFolder, "Script.txt");
		string originalScript = File.ReadAllText(scriptPath);

		EditorTab script = documents.Layout.ActiveTab!;
		EditorTab notes = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;

		DocumentSession.ViewOf(script)!.Editor.Document.Insert(0, "typed ");
		DocumentSession.ViewOf(notes)!.Editor.Document.Insert(0, "typed ");

		Assert.IsFalse(await confirmation.ConfirmAllAsync(documents, CancellationToken.None));

		Assert.AreEqual(originalScript, File.ReadAllText(scriptPath), "The Yes of the first question is carried out only when every question was answered.");
		Assert.AreEqual(2, documents.GetModifiedDocuments().Count);
	});

	[TestMethod]
	public void TheTabOfTheDocumentThatIsAskedAboutIsShown() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Cancel);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();

		EditorTab script = documents.Layout.ActiveTab!;
		EditorTab notes = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;

		// The notes are active and clean; the script, in another tab, has unsaved text.
		DocumentSession.ViewOf(script)!.Editor.Document.Insert(0, "typed ");
		Assert.AreSame(notes, documents.Layout.ActiveTab);

		_ = await confirmation.ConfirmAllAsync(documents, CancellationToken.None);

		Assert.AreSame(script, documents.Layout.ActiveTab, "The user sees which file the question is about.");
	});

	[TestMethod]
	public void AFailedSave_AsksToTryAgainAndGivingUpKeepsTheText() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes, MessageBoxOutcome.Retry, MessageBoxOutcome.Cancel);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();
		string notesPath = Path.Combine(studio.Root, "Notes.txt");
		EditorTab notes = (await documents.OpenAsync(notesPath))!;

		DocumentSession.ViewOf(notes)!.Editor.Document.Insert(0, "typed ");

		// The file cannot be written (a read-only file), however often it is tried. A file that another program changed is a different question (SaveConflictTests).
		File.SetAttributes(notesPath, FileAttributes.ReadOnly);

		try
		{
			bool mayClose = await confirmation.ConfirmAllAsync(documents, CancellationToken.None);

			Assert.IsFalse(mayClose);
			Assert.AreEqual(3, messages.Questions.Count);
			Assert.AreEqual(MessageBoxButtons.RetryCancel, messages.Questions[1].Buttons);
			Assert.AreEqual(MessageBoxButtons.RetryCancel, messages.Questions[2].Buttons);
			Assert.AreEqual(OriginalNotes, File.ReadAllText(notesPath));
			Assert.IsTrue(documents.IsModified(notes.DocumentUri), "The typed text is still there.");
		}
		finally
		{
			File.SetAttributes(notesPath, FileAttributes.Normal);
		}
	});

	[TestMethod]
	public void WithNothingUnsaved_NoQuestionIsAsked() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var confirmation = studio.Services.GetRequiredService<DocumentCloseConfirmation>();

		Assert.IsTrue(await confirmation.ConfirmAllAsync(documents, CancellationToken.None));
		Assert.AreEqual(0, messages.Questions.Count);
	});
}
