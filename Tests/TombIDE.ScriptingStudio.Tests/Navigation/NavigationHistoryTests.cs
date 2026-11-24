using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System.IO;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Navigation;

/// <summary>
/// The navigation history (plan T14): back, forward and go to last edit over one history for the workbench, their availability, their keys and
/// their buttons.
/// </summary>
[TestClass]
public class NavigationHistoryTests
{
	private static string Text => string.Concat(Enumerable.Range(1, 80).Select(static line => $"line {line}\r\n"));

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(seed: studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), Text);
			File.WriteAllText(Path.Combine(studio.Root, "Notes.txt"), Text);
		});

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	[TestMethod]
	public void BackAndForwardWalkAcrossTwoFiles() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		Assert.IsFalse(commands.CanRun(StudioCommandIds.NavigationBack), "A fresh history has nowhere to go.");
		Assert.IsFalse(commands.CanRun(StudioCommandIds.NavigationForward));

		// The user is at line 20 of the script, then jumps to line 50 of the notes.
		documents.ActiveView!.Editor.CaretOffset = documents.ActiveView.Editor.Document.GetLineByNumber(20).Offset;

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(notes, 49));

		Assert.IsTrue(commands.CanRun(StudioCommandIds.NavigationBack));
		Assert.IsFalse(commands.CanRun(StudioCommandIds.NavigationForward));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.NavigationBack));

		Assert.AreEqual("Script.txt", DocumentSession.TitleOf(documents.Layout.ActiveTab!));
		Assert.AreEqual(20, documents.ActiveView!.Editor.TextArea.Caret.Line);
		Assert.IsTrue(commands.CanRun(StudioCommandIds.NavigationForward));
		Assert.IsFalse(commands.CanRun(StudioCommandIds.NavigationBack));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.NavigationForward));

		Assert.AreEqual("Notes.txt", DocumentSession.TitleOf(documents.Layout.ActiveTab!));
		Assert.AreEqual(50, documents.ActiveView!.Editor.TextArea.Caret.Line);
		Assert.IsFalse(commands.CanRun(StudioCommandIds.NavigationForward));
	});

	[TestMethod]
	public void APlaceFollowsItsFileWhenTheFileIsRenamed() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string notes = Path.Combine(studio.Root, "Notes.txt");
		string renamed = Path.Combine(studio.Root, "Renamed.txt");

		// The user is in the notes, then leaves for the script; the place of the notes is in the history.
		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(notes, 29));
		_ = await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.ScriptFolder, "Script.txt")));

		Assert.IsTrue(await documents.RenameAsync(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(notes), renamed));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.NavigationBack));

		Assert.AreEqual("Renamed.txt", DocumentSession.TitleOf(documents.Layout.ActiveTab!));
		Assert.AreEqual(30, documents.ActiveView!.Editor.TextArea.Caret.Line);
	});

	[TestMethod]
	public void ACloseFileIsOpenedAgainToShowItsPlace() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string notes = Path.Combine(studio.Root, "Notes.txt");

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(notes, 39));
		_ = await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.ScriptFolder, "Script.txt")));

		// The notes are closed; the place stays in the history.
		EditorTab notesTab = documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(notes))!;

		Assert.IsTrue((await documents.Closer.CloseAsync(notesTab)).Succeeded);
		Assert.IsNull(documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(notes)));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.NavigationBack));

		Assert.AreEqual("Notes.txt", DocumentSession.TitleOf(documents.Layout.ActiveTab!), "The closed file was opened again.");
		Assert.AreEqual(40, documents.ActiveView!.Editor.TextArea.Caret.Line);
	});

	[TestMethod]
	public void APlaceInADeletedFileIsForgottenAndTheStepTriesTheNextPlace() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		File.WriteAllText(Path.Combine(studio.Root, "Gone.txt"), Text);

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string gone = Path.Combine(studio.Root, "Gone.txt");

		// Places: the script (line 5), then the gone file (line 15), then the notes.
		documents.ActiveView!.Editor.CaretOffset = documents.ActiveView.Editor.Document.GetLineByNumber(5).Offset;

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(gone, 14));
		_ = await navigation.GoToAsync(NavigationTarget.ForFile(Path.Combine(studio.Root, "Notes.txt")));

		EditorTab goneTab = documents.Layout.FindTab(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(gone))!;

		_ = await documents.Closer.CloseAsync(goneTab);
		File.Delete(gone);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.NavigationBack));

		// The place in the missing file went, and back reached the script it left before.
		Assert.AreEqual("Script.txt", DocumentSession.TitleOf(documents.Layout.ActiveTab!));
	});

	[TestMethod]
	public void LastEditReturnsToTheLastEditAcrossTabSwitches() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<INavigationService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsFalse(commands.CanRun(StudioCommandIds.NavigationLastEdit), "No edit has been made.");

		// An edit at line 33 of the script, then the user moves to the notes and looks around there.
		var scriptEditor = documents.ActiveView!.Editor;

		scriptEditor.CaretOffset = scriptEditor.Document.GetLineByNumber(33).Offset;
		scriptEditor.Document.Insert(scriptEditor.CaretOffset, "edited ");

		// An edit joins the history while the editor has the keyboard focus (the user typing), which an off-screen window cannot give it, so the edit is recorded the way the observer does.
		documents.History.RecordEdit(documents.ActiveView.NavigationObserver!.CreateLocation(), new Nickelony.CodeKit.Text.StringTextSnapshot(scriptEditor.Text));

		_ = await navigation.GoToAsync(NavigationTarget.ForPosition(Path.Combine(studio.Root, "Notes.txt"), 60));

		Assert.AreEqual("Notes.txt", DocumentSession.TitleOf(documents.Layout.ActiveTab!));
		Assert.IsTrue(commands.CanRun(StudioCommandIds.NavigationLastEdit));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.NavigationLastEdit));

		Assert.AreEqual("Script.txt", DocumentSession.TitleOf(documents.Layout.ActiveTab!));
		Assert.AreEqual(33, documents.ActiveView!.Editor.TextArea.Caret.Line);
	});

	[TestMethod]
	public void TheCommandsAreInTheEditMenuAndTheFirstTwoButtonsOfTheToolbarRow() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		MenuItem edit = studio.View.Menu.Items.OfType<MenuItem>().Single(static item => MenuHeader.Of(item.Header) == "Edit");

		// The navigation commands follow the editing commands of the core (they register later), and Edit comes before View.
		string[] headers = [.. edit.Items.OfType<MenuItem>().Select(static item => MenuHeader.Of(item.Header))];

		CollectionAssert.AreEqual(new[] { "Navigate Back", "Navigate Forward", "Go to Last Edit Location" }, headers[^3..]);

		string[] menus = [.. studio.View.Menu.Items.OfType<MenuItem>().Select(static item => MenuHeader.Of(item.Header))];

		Assert.IsTrue(Array.IndexOf(menus, "Edit") < Array.IndexOf(menus, "View"), "Edit comes before View.");

		ToolBar main = studio.View.Toolbars.ToolBars[0];
		Button[] buttons = main.Items.OfType<Button>().ToArray();
		Button[] navigationButtons = buttons[..2];

		// Back and forward come first in the main toolbar (by the placement order of the commands), and the buttons of the WinForms toolbar follow (new, save, save all, undo, redo, cut, copy, paste, build).
		Assert.AreEqual(11, buttons.Length);
		StringAssert.Contains(navigationButtons[0].ToolTip?.ToString() ?? string.Empty, "Back");
		StringAssert.Contains(navigationButtons[1].ToolTip?.ToString() ?? string.Empty, "Forward");
		Assert.IsFalse(navigationButtons[0].IsEnabled && navigationButtons[1].IsEnabled, "Back and forward are grey while the history is empty.");
		Assert.IsNotNull(navigationButtons[0].Content, "The button has its arrow icon.");
		Assert.IsNotNull(navigationButtons[1].Content);
	});

	[TestMethod]
	public void TheKeysAreAltLeftAltRightTheMouseButtonsAndAChordForTheLastEdit() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.NavigationBack) ?? string.Empty, "Left");
		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.NavigationForward) ?? string.Empty, "Right");
		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.NavigationLastEdit) ?? string.Empty, "K");

		WorkbenchKeyBinding[] declared = [.. new NavigationKeyBindings().CreateKeyBindings(PrimaryModifierProfile.Windows)];
		KeyStroke[] backStrokes = [.. declared.Single(static binding => binding.CommandId == StudioCommandIds.NavigationBack).DefaultBindings.SelectMany(static chord => chord.Strokes.ToArray())];
		KeyStroke[] forwardStrokes = [.. declared.Single(static binding => binding.CommandId == StudioCommandIds.NavigationForward).DefaultBindings.SelectMany(static chord => chord.Strokes.ToArray())];

		Assert.IsTrue(backStrokes.Any(static stroke => stroke.Key == KeyCode.MouseBack), "The back button of the mouse goes back.");
		Assert.IsTrue(forwardStrokes.Any(static stroke => stroke.Key == KeyCode.MouseForward), "The forward button of the mouse goes forward.");
		Assert.IsTrue(declared.All(static binding => binding.Scope == KeyScope.Global), "They work from every pane.");
	});
}
