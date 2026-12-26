using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// A tab closed with the answer No to the save question takes its unsaved text along: nothing stays tracked as unsaved, so the exit of TombIDE
/// asks nothing and a later open shows the file again. Every way to close a tab goes through the same closer, and each is pinned here.
/// </summary>
[TestClass]
public class CloseDropsTextTests
{
	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	// Types into the tab and waits until the store holds the text, as it does a moment after real typing.
	private static async Task TypeAsync(DocumentSession documents, EditorTab tab, string text)
	{
		DocumentUri uri = tab.DocumentUri;

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, text);

		await WpfTestHost.WaitUntilAsync(() => documents.Store.TryGetSnapshot(uri, out var snapshot) && snapshot.IsDirty, "The typed text reaches the store");
	}

	// Nothing is unsaved any more, the exit asks nothing, and the file is untouched.
	private static async Task AssertNothingLeftAsync(StudioHarness studio, ScriptedMessageBox messages, int questionsBefore)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		await WpfTestHost.WaitUntilAsync(() => documents.GetModifiedDocuments().Count == 0, "The text goes with the last tab");

		Assert.IsFalse(studio.Services.GetRequiredService<DocumentExitParticipant>().HasUnsavedWork);
		Assert.IsTrue(await studio.Services.GetRequiredService<StudioCloseCoordinator>().CanCloseAsync(CancellationToken.None));
		Assert.AreEqual(questionsBefore, messages.Questions.Count, "The exit asks nothing more.");
	}

	[TestMethod]
	public void ClosingTheLastTabOfAModifiedDocumentWithNo_LeavesNothingForTheExitToAsk() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.ActiveTab!;
		string path = tab.DocumentUri.LocalPath!;
		string original = File.ReadAllText(path);

		await TypeAsync(documents, tab, "typed ");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileClose));
		Assert.AreEqual(1, messages.Questions.Count);

		await AssertNothingLeftAsync(studio, messages, 1);

		Assert.AreEqual(original, File.ReadAllText(path), "No leaves the file as it is.");

		// The next open reads the file again.
		EditorTab reopened = (await documents.OpenAsync(path))!;

		Assert.AreEqual(original, DocumentSession.GetView(reopened)!.Editor.Document.Text);
		Assert.IsFalse(documents.IsModified(reopened.DocumentUri));
	});

	[TestMethod]
	public void TheClearBookmarksQuestion_IsTitledWithTheCommand() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		var view = documents.ActiveView;

		Assert.IsNotNull(view);

		view.ToggleBookmark();

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.EditClearBookmarks));
		Assert.AreEqual(1, messages.Questions.Count);
		Assert.AreEqual("Clear Bookmarks", messages.Questions[0].Caption, "Every box of the studio is titled; this one with the title of its command, from the string table.");
		StringAssert.Contains(messages.Questions[0].Message, "clear all bookmarks");
		Assert.AreEqual(1, view.BookmarkedLines.Count, "No keeps the bookmark.");
	});

	[TestMethod]
	public void ClosingATabRightAfterTheTyping_WithNo_LeavesNothingForTheExitToAsk() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		// The text has not reached the store yet when the question is asked.
		documents.ActiveView!.Editor.Document.Insert(0, "typed ");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileClose));
		Assert.AreEqual(1, messages.Questions.Count);

		await AssertNothingLeftAsync(studio, messages, 1);
	});

	[TestMethod]
	public void CloseAll_WithNo_LeavesNothingForTheExitToAsk() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		await TypeAsync(documents, documents.Layout.ActiveTab!, "typed ");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileCloseAll));
		Assert.AreEqual(1, messages.Questions.Count);

		await AssertNothingLeftAsync(studio, messages, 1);
	});

	[TestMethod]
	public void CloseOthers_WithNo_LeavesNothingForTheExitToAsk() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab modified = documents.Layout.ActiveTab!;
		string path = Path.Combine(studio.Root, "Other.txt");

		await File.WriteAllTextAsync(path, "other\r\n");

		EditorTab other = (await documents.OpenAsync(path))!;

		await TypeAsync(documents, modified, "typed ");

		documents.Layout.Activate(other);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabCloseOthers));
		Assert.AreEqual(1, messages.Questions.Count);

		await AssertNothingLeftAsync(studio, messages, 1);
	});

	// The close button of a tab and the middle click both reach the closer as a request for one tab.
	[TestMethod]
	public void ClosingATabByTheCloserRequestOfTheDockWithNo_LeavesNothingForTheExitToAsk() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.ActiveTab!;

		await TypeAsync(documents, tab, "typed ");

		EditorTabCloseResult result = await documents.Closer.CloseAsync([tab]);

		Assert.AreEqual(EditorTabCloseOutcome.Closed, result.Outcome);
		Assert.AreEqual(1, messages.Questions.Count);

		await AssertNothingLeftAsync(studio, messages, 1);
	});
}
