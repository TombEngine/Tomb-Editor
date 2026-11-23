using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The shortcuts of the file commands work from every pane (plan, tests of the documents phase): the key goes to the global tier whatever the focus is, and
/// a key of the editor tier waits until an editor has the focus.
/// </summary>
[TestClass]
public class ShortcutTests
{
	private static KeyPress Press(KeyCode key, KeyModifiers modifiers = KeyModifiers.Control)
		=> new(key, key, modifiers);

	[TestMethod]
	public void ASavePressedOutsideTheEditor_SavesTheActiveDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		DocumentSession.ViewOf(tab)!.Editor.Document.Insert(0, "typed ");

		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		Assert.IsFalse(studio.Provider.GetRequiredService<IEditorFocusProbe>().IsEditorFocused, "No editor has the focus, as when a pane of the side bar has it.");

		Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(Press(KeyCode.S)));

		await WpfTestHost.WaitUntilAsync(() => !documents.IsModified(tab.DocumentUri), "the key saved the document");

		Assert.AreEqual("typed some notes\r\n", File.ReadAllText(path));
	});

	[TestMethod]
	public void ACloseKeyPressedOutsideTheEditor_ClosesTheActiveTabAfterTheDirtyPrompt() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.Enqueue(MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		DocumentSession.ViewOf(tab)!.Editor.Document.Insert(0, "typed ");

		Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(Press(KeyCode.W)));

		await WpfTestHost.WaitUntilAsync(() => documents.Layout.FindTab(tab.DocumentUri) is null, "the tab closed");

		Assert.AreEqual(1, messages.Questions.Count, "The dirty document asked before it went.");
		Assert.AreEqual("typed some notes\r\n", File.ReadAllText(path), "Yes saved it.");
	});

	[TestMethod]
	public void ACloseAllChord_CompletesWhenTheSecondStrokeIsAKeyThatClosesATab_AndTheFirstStrokeAloneChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		// Review of phase 8, finding 8: Ctrl+K Ctrl+W (close all) shares its prefix with the chords of the editor tier, and its second stroke is the key of Close.
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;

		Assert.AreEqual(KeyStrokeDispatchOutcome.Pending, keys.Dispatch(Press(KeyCode.K)), "The first stroke waits for the second.");
		Assert.IsNotNull(documents.Layout.FindTab(tab.DocumentUri), "The first stroke closed nothing.");
		Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(Press(KeyCode.W)), "The second stroke completes the chord and is not the Close key.");

		await WpfTestHost.WaitUntilAsync(() => documents.Layout.FindTab(tab.DocumentUri) is null, "close all closed the tab");
	});

	[TestMethod]
	public void AKeyOfTheEditorTier_IsLeftToTheControlWhileNoEditorHasTheFocus() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;
		var editor = DocumentSession.ViewOf(tab)!.Editor;

		editor.Document.Insert(0, "typed ");

		// Ctrl+Z in a text box of a pane (the search box of a side bar) undoes that box, not the document.
		Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(Press(KeyCode.Z)));
		Assert.AreEqual("typed some notes\r\n", editor.Text);
	});
}
