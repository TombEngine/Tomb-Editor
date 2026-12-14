using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Files;
using System.IO;
using System.Text.Json;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Palette;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombIDE.ScriptingStudio.Workbench.Session;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The string table editor (plan phase 6): a second view of the document of a language file, edited by minimal text edits, with the history of the document.
/// </summary>
[TestClass]
public class StringTableEditorTests
{
	private const string English = "; header comment\r\n[Strings]\r\nOne\r\nTwo ; keep me\r\n\r\n[PSXStrings]\r\nThree\r\n[ExtraNG]\r\n0: Zero\r\n";

	private static Task<StudioHarness> StartAsync(string english = English)
		=> StudioHarness.StartAsync(seed: studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), english);
		});

	private static string EnglishPath(StudioHarness studio)
		=> Path.Combine(studio.ScriptFolder, "English.txt");

	private static async Task<(StringTableEditor Table, EditorTab Tab)> OpenTableAsync(StudioHarness studio)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(EnglishPath(studio)))!;

		return ((StringTableEditor)DocumentSession.EditorOf(tab)!, tab);
	}

	private static async Task<ScriptEditorView> OpenCodeAsync(StudioHarness studio)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(EnglishPath(studio), editorId: TextStudioEditor.Id))!;

		return DocumentSession.GetView(tab)!;
	}

	[TestMethod]
	public void ALanguageFile_OpensInTheStringTable_WithTheRowsOfItsSections() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, EditorTab tab) = await OpenTableAsync(studio);

		Assert.AreEqual(IrisScriptLanguage.StringTableEditorId, DocumentSession.EditorOf(tab)!.EditorId);
		Assert.IsNull(DocumentSession.GetView(tab), "The table has no text view.");
		CollectionAssert.AreEqual(new[] { "Strings", "PSXStrings", "ExtraNG" }, table.ViewModel.Sections.Select(static section => section.Name).ToArray());
		Assert.AreEqual("Two", table.ViewModel.Sections[0].Rows[1].Text);
		Assert.AreEqual("$0002", table.ViewModel.Sections[1].Rows[0].Hex, "The numbering continues across the sections.");
		Assert.IsFalse(table.ViewModel.IsReadOnly);
	});

	// Parity recheck P13: WinForms titled the tab of the designer "<file> [Strings]", so it is told from the code tab of the same file.
	[TestMethod]
	public void TheTabOfTheTable_IsTitledWithItsSuffix_AndTheCodeTabOfTheSameFileIsNot() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(_, EditorTab tableTab) = await OpenTableAsync(studio);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab codeTab = (await documents.OpenAsync(EnglishPath(studio), editorId: TextStudioEditor.Id))!;

		Assert.AreEqual("English.txt [Strings]", DocumentSession.GetTabTitle(tableTab));
		Assert.AreEqual("English.txt", DocumentSession.GetTabTitle(codeTab));
		Assert.AreEqual("English.txt", DocumentSession.GetTitle(tableTab), "The file name stays the name of the document.");

		var dock = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.Workbench.Layouts.StudioLayoutService>().Dock!;

		dock.Presenter.Refresh();

		string[] titles = [.. dock.Manager.Layout.Descendents().OfType<AvalonDock.Layout.LayoutDocument>().Select(static document => document.Title)];

		CollectionAssert.Contains(titles, "English.txt [Strings]");
		CollectionAssert.Contains(titles, "English.txt");
	});

	// Parity recheck P14: the status bar of WinForms showed the row and the zoom of the string editor, with the button that resets the zoom.
	[TestMethod]
	public void TheStatusBar_ShowsTheRowAndTheZoomOfTheTable_AndTheButtonResetsTheZoom() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);

		var bar = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.StatusBar.StatusBarService>();
		var row = (System.Windows.Controls.TextBlock)bar.Left.Single(static segment => segment.Id == "stringTableRow").Content;
		var zoom = (System.Windows.Controls.Button)bar.Right.Single(static segment => segment.Id == "stringTableZoom").Content;

		table.ViewModel.SelectedSection = table.ViewModel.Sections[0];
		table.ViewModel.Sections[0].SelectedRow = table.ViewModel.Sections[0].Rows[1];

		Assert.AreEqual(System.Windows.Visibility.Visible, row.Visibility);
		Assert.AreEqual("Row 2 of 2", row.Text);
		Assert.AreEqual(System.Windows.Visibility.Collapsed, zoom.Visibility, "No zoom item at 100 %.");

		table.ViewModel.ZoomInCommand.Execute(null);

		Assert.AreEqual(System.Windows.Visibility.Visible, zoom.Visibility);
		Assert.AreEqual("Zoom: 115%", zoom.Content);

		zoom.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

		Assert.AreEqual(100, table.ViewModel.ZoomPercent);
		Assert.AreEqual(System.Windows.Visibility.Collapsed, zoom.Visibility);

		// The text editor of the same file is not a table: its own items show, and these go.
		_ = await OpenCodeAsync(studio);

		Assert.AreEqual(System.Windows.Visibility.Collapsed, row.Visibility);
	});

	[TestMethod]
	public void AFileWithANegativeLine_OpensInTheStringTable_CountedFromTheEndOfTheStoredText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var modes = studio.Services.GetRequiredService<StudioPaletteModes>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		// The table has no text view, so the line count comes from the document in the store; the row of the last line is revealed.
		await modes.OpenFileAsync(new FileOpenRequest(EnglishPath(studio), new LineColumnQuery(-1, null)), CancellationToken.None);

		Assert.AreEqual(IrisScriptLanguage.StringTableEditorId, DocumentSession.EditorOf(documents.Layout.ActiveTab)!.EditorId);
		Assert.AreEqual("English.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));
	});

	[TestMethod]
	public void AnEditInTheGrid_ShowsInTheTextView_AsTheMinimalEdit() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		ScriptEditorView code = await OpenCodeAsync(studio);

		table.ViewModel.Sections[0].Rows[1].Text = "Changed; text";

		Assert.AreEqual(English.Replace("Two ; keep me", "Changed\\x3B text ; keep me", StringComparison.Ordinal), code.Editor.Text, "Only the span of the row changed: the comments and the spacing stayed.");
		Assert.IsTrue(studio.Services.GetRequiredService<DocumentSession>().IsModified(code.DocumentUri!), "One dirty state for both views.");
		Assert.AreEqual(English, File.ReadAllText(EnglishPath(studio)), "Nothing was written to the file.");
	});

	[TestMethod]
	public void AnEditInTheTextView_ShowsInTheGrid() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		ScriptEditorView code = await OpenCodeAsync(studio);

		code.Editor.Document.Replace(code.Editor.Text.IndexOf("One", StringComparison.Ordinal), 3, "Uno");
		await code.DocumentView.PublishPendingEditsAsync();

		Assert.AreEqual("Uno", table.ViewModel.Sections[0].Rows[0].Text);
	});

	[TestMethod]
	public void OneUndo_ReachesBothViews_WhicheverViewMadeTheEdit() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, _) = await OpenTableAsync(studio);
		ScriptEditorView code = await OpenCodeAsync(studio);

		table.ViewModel.Sections[0].Rows[0].Text = "Uno";

		Assert.AreEqual(1, code.Editor.Text.Split("Uno").Length - 1);

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(code.DocumentUri!));

		Assert.AreEqual(English, code.Editor.Text, "One edit of the grid is one undo step.");
		Assert.AreEqual("One", table.ViewModel.Sections[0].Rows[0].Text);

		_ = await documents.Undo.RedoAsync(documents.Undo.GetOrCreateHistory(code.DocumentUri!));

		Assert.AreEqual("Uno", table.ViewModel.Sections[0].Rows[0].Text);
	});

	// Parity recheck P16: an undo or a redo selects the string that it changed, in its section.
	[TestMethod]
	public void UndoAndRedo_SelectTheStringTheyChanged_InItsSection() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, _) = await OpenTableAsync(studio);

		table.ViewModel.Sections[1].Rows[0].Text = "Tres";

		table.ViewModel.SelectedSection = table.ViewModel.Sections[0];
		table.ViewModel.Sections[0].SelectedRow = table.ViewModel.Sections[0].Rows[0];

		Assert.AreEqual("Strings", table.ViewModel.SelectedSection!.Name);

		DocumentUri uri = DocumentUri.FromLocalPath(EnglishPath(studio));

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(uri));

		Assert.AreEqual("PSXStrings", table.ViewModel.SelectedSection!.Name, "The undo shows the section of the string that it put back.");
		Assert.AreEqual("Three", table.ViewModel.SelectedSection.SelectedRow!.Text);

		table.ViewModel.SelectedSection = table.ViewModel.Sections[0];

		_ = await documents.Undo.RedoAsync(documents.Undo.GetOrCreateHistory(uri));

		Assert.AreEqual("PSXStrings", table.ViewModel.SelectedSection!.Name, "So does the redo.");
		Assert.AreEqual("Tres", table.ViewModel.SelectedSection.SelectedRow!.Text);
	});

	[TestMethod]
	public void TheGridAlone_RecordsItsEditsInTheHistory_AndUndoRestoresThem() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, EditorTab tab) = await OpenTableAsync(studio);

		table.ViewModel.Sections[0].Rows[0].Text = "Uno";
		table.ViewModel.Sections[0].Rows[1].Text = "Dos";

		// The Edit menu's undo reaches the history of the document, though the table has no text view.
		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsTrue(commands.CanRun("edit.undo"));
		_ = await commands.RunAsync(new CommandRunRequest("edit.undo"));

		Assert.AreEqual("Two", table.ViewModel.Sections[0].Rows[1].Text);
		Assert.AreEqual("Uno", table.ViewModel.Sections[0].Rows[0].Text);

		_ = await commands.RunAsync(new CommandRunRequest("edit.undo"));

		Assert.AreEqual("One", table.ViewModel.Sections[0].Rows[0].Text);
		Assert.IsFalse(documents.IsModified(tab.DocumentUri), "The history knows the saved point: undoing every edit leaves the document clean.");
	});

	[TestMethod]
	public void SavingFromEitherView_WritesTheDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		(StringTableEditor table, EditorTab tabOfTable) = await OpenTableAsync(studio);
		ScriptEditorView code = await OpenCodeAsync(studio);

		table.ViewModel.Sections[0].Rows[0].Text = "Uno";
		documents.Layout.Activate(tabOfTable);
		_ = await commands.RunAsync(new CommandRunRequest("file.save"));

		StringAssert.Contains(File.ReadAllText(EnglishPath(studio)), "Uno");
		Assert.IsFalse(documents.IsModified(code.DocumentUri!));

		code.Editor.Document.Replace(code.Editor.Text.IndexOf("Uno", StringComparison.Ordinal), 3, "Eins");
		await code.DocumentView.PublishPendingEditsAsync();
		documents.Layout.Activate(documents.Layout.FindTabs(code.DocumentUri!).Single(static tab => DocumentSession.GetView(tab) is not null));
		_ = await commands.RunAsync(new CommandRunRequest("file.save"));

		StringAssert.Contains(File.ReadAllText(EnglishPath(studio)), "Eins");
		Assert.AreEqual("Eins", table.ViewModel.Sections[0].Rows[0].Text);
	});

	[TestMethod]
	public void AFileThatIsNoStringTable_StaysReadOnly_AndIsNeverRewritten() => WpfTestHost.RunAsync(async () =>
	{
		const string Broken = "[Strings]\r\nOne\r\n[ExtraNG]\r\nnot a row\r\n";

		await using StudioHarness studio = await StartAsync(Broken);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, EditorTab tab) = await OpenTableAsync(studio);

		Assert.IsTrue(table.ViewModel.IsReadOnly);
		StringAssert.Contains(table.ViewModel.Message, "not a string table");

		Assert.IsFalse(documents.IsModified(tab.DocumentUri), "No edit reached the document.");

		// A command that is run directly (RelayCommand.Execute does not look at CanExecute) must do nothing on a table that is read-only, not throw or write.
		table.ViewModel.AddStringCommand.Execute(null);
		table.ViewModel.RemoveLastStringCommand.Execute(null);
		table.ViewModel.ClearStringCommand.Execute(null);

		Assert.IsFalse(documents.IsModified(tab.DocumentUri), "A read-only table writes nothing, whatever calls it.");

		// The code view fixes it, and the grid follows.
		ScriptEditorView code = await OpenCodeAsync(studio);

		code.Editor.Document.Replace(code.Editor.Text.IndexOf("not a row", StringComparison.Ordinal), 9, "0: Fixed");
		await code.DocumentView.PublishPendingEditsAsync();

		Assert.IsFalse(table.ViewModel.IsReadOnly);
		Assert.AreEqual("Fixed", table.ViewModel.Sections[1].Rows[0].Text);
	});

	[TestMethod]
	public void ATableThatTurnedReadOnly_KeepsItsRows_AndRefusesTheCommitOfACell() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, EditorTab tab) = await OpenTableAsync(studio);
		ScriptEditorView code = await OpenCodeAsync(studio);

		// The text view breaks the file: the grid keeps the rows it had, and says why it cannot be edited.
		code.Editor.Document.Replace(code.Editor.Text.IndexOf("0: Zero", StringComparison.Ordinal), 7, "not a row");
		await code.DocumentView.PublishPendingEditsAsync();

		Assert.IsTrue(table.ViewModel.IsReadOnly);
		Assert.IsTrue(table.ViewModel.Sections.Count > 0, "The rows of the last valid text stay on show.");

		string broken = code.Editor.Text;

		table.ViewModel.CommitValue(table.ViewModel.Sections[0].Rows[0], "Hacked");
		table.ViewModel.Sections[0].Rows[0].Text = "Hacked again";

		Assert.AreEqual(broken, code.Editor.Text, "A commit on a read-only table writes nothing.");
		Assert.IsTrue(documents.IsModified(tab.DocumentUri), "The only change is the one of the text view.");
	});

	[TestMethod]
	public void WhenTheCodeViewWasOpenFirst_AnEditInTheGrid_IsOneUndoStepOfTheSameHistory() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		// The code view opens first, so its editor holds the recording and the table only follows.
		ScriptEditorView code = await OpenCodeAsync(studio);
		var table = (StringTableEditor)DocumentSession.EditorOf((await documents.OpenAsync(EnglishPath(studio), editorId: IrisScriptLanguage.StringTableEditorId))!)!;

		table.ViewModel.Sections[0].Rows[0].Text = "Uno";
		table.ViewModel.Sections[0].Rows[1].Text = "Dos";

		StringAssert.Contains(code.Editor.Text, "Uno");
		StringAssert.Contains(code.Editor.Text, "Dos");

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(code.DocumentUri!));

		Assert.AreEqual("Two", table.ViewModel.Sections[0].Rows[1].Text, "One edit of the grid is one undo step, recorded by the code view.");
		Assert.AreEqual("Uno", table.ViewModel.Sections[0].Rows[0].Text);
		Assert.AreEqual(English.Replace("One", "Uno", StringComparison.Ordinal), code.Editor.Text);

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(code.DocumentUri!));

		Assert.AreEqual(English, code.Editor.Text);
		Assert.IsFalse(documents.IsModified(code.DocumentUri!), "Undoing every edit leaves the document clean.");
	});

	[TestMethod]
	public void TwoLanguageFiles_HaveTwoTablesAndTwoHistories() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string frenchPath = Path.Combine(studio.ScriptFolder, "French.txt");

		File.WriteAllText(frenchPath, "[Strings]\r\nUn\r\nDeux\r\n");

		(StringTableEditor english, EditorTab englishTab) = await OpenTableAsync(studio);
		EditorTab french = (await documents.OpenAsync(frenchPath))!;
		var frenchTable = (StringTableEditor)DocumentSession.EditorOf(french)!;

		english.ViewModel.Sections[0].Rows[0].Text = "Uno";
		frenchTable.ViewModel.Sections[0].Rows[0].Text = "Premier";

		Assert.IsTrue(documents.IsModified(englishTab.DocumentUri));
		Assert.IsTrue(documents.IsModified(french.DocumentUri));

		// The undo of one file leaves the other as it is.
		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(french.DocumentUri));

		Assert.AreEqual("Un", frenchTable.ViewModel.Sections[0].Rows[0].Text);
		Assert.AreEqual("Uno", english.ViewModel.Sections[0].Rows[0].Text);
		Assert.IsFalse(documents.IsModified(french.DocumentUri));
		Assert.IsTrue(documents.IsModified(englishTab.DocumentUri));
	});

	[TestMethod]
	public void StringsOfAnExtraNgSection_CanBeAddedAndRemoved_AsUndoableEdits() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, _) = await OpenTableAsync(studio);
		ScriptEditorView code = await OpenCodeAsync(studio);

		table.ViewModel.SelectedSection = table.ViewModel.Sections[2];
		table.ViewModel.AddStringCommand.Execute(null);

		Assert.AreEqual(2, table.ViewModel.Sections[2].Rows.Count);
		StringAssert.EndsWith(code.Editor.Text, "0: Zero\r\n1: NULL\r\n");

		table.ViewModel.RemoveLastStringCommand.Execute(null);

		Assert.AreEqual(1, table.ViewModel.Sections[2].Rows.Count);
		Assert.AreEqual(English, code.Editor.Text);

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(code.DocumentUri!));

		Assert.AreEqual(2, table.ViewModel.Sections[2].Rows.Count, "The removal is one undo step.");

		// A normal section takes no new string.
		table.ViewModel.SelectedSection = table.ViewModel.Sections[0];

		Assert.IsFalse(table.ViewModel.AddStringCommand.CanExecute(null));
	});

	[TestMethod]
	public void ClearingAString_WritesNull_AndTheSectionKeysMoveBetweenTheTabs() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		StringTableViewModel model = table.ViewModel;

		model.SelectedSection!.SelectedRow = model.SelectedSection.Rows[0];
		model.ClearStringCommand.Execute(null);

		Assert.AreEqual("NULL", model.Sections[0].Rows[0].Text);
		Assert.IsTrue(model.Sections[0].Rows[0].IsNull);

		model.NextSectionCommand.Execute(null);
		Assert.AreEqual("PSXStrings", model.SelectedSection.Name);

		model.PreviousSectionCommand.Execute(null);
		model.PreviousSectionCommand.Execute(null);
		Assert.AreEqual("Strings", model.SelectedSection.Name, "The first tab is the bound.");
	});

	[TestMethod]
	public void TheCodeView_OfAFileThatIsOpenInTheTable_OpensBesideIt_AndNeitherFails() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		(_, EditorTab tabOfTable) = await OpenTableAsync(studio);

		Assert.IsTrue(commands.CanRun(DesignerCommandIdsForTests.ViewCode));
		_ = await commands.RunAsync(new CommandRunRequest(DesignerCommandIdsForTests.ViewCode));

		IReadOnlyList<EditorTab> tabs = documents.Layout.FindTabs(tabOfTable.DocumentUri);

		Assert.AreEqual(2, tabs.Count);
		Assert.AreNotSame(tabs[0].Group, tabs[1].Group, "The two editors of the file are in two groups.");

		// Asking again finds them: no third tab, no failure.
		EditorTab? again = await documents.OpenAsync(EnglishPath(studio), editorId: TextStudioEditor.Id);
		EditorTab? tableAgain = await documents.OpenAsync(EnglishPath(studio), editorId: IrisScriptLanguage.StringTableEditorId);

		Assert.IsNotNull(again);
		Assert.IsNotNull(tableAgain);
		Assert.AreEqual(2, documents.Layout.FindTabs(tabOfTable.DocumentUri).Count);

		// The file can be shown as a table again from the text tab.
		documents.Layout.Activate(tabs.Single(static tab => DocumentSession.GetView(tab) is not null));

		Assert.IsTrue(commands.CanRun(DesignerCommandIdsForTests.ViewDesigner));
	});

	[TestMethod]
	public void TheAvailabilityOfViewDesigner_FollowsTheText_AndNotAStaleAnswer() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView code = await OpenCodeAsync(studio);

		Assert.IsTrue(commands.CanRun(DesignerCommandIdsForTests.ViewDesigner));
		Assert.IsTrue(commands.CanRun(DesignerCommandIdsForTests.ViewDesigner), "The same text asks the same question twice.");

		// The text of a script is no string table: the answer is not kept across a change.
		code.Editor.Text = "[Level]\r\nName=Temple\r\n";

		Assert.IsFalse(commands.CanRun(DesignerCommandIdsForTests.ViewDesigner));

		code.Editor.Text = English;

		Assert.IsTrue(commands.CanRun(DesignerCommandIdsForTests.ViewDesigner));
	});

	[TestMethod]
	public void BothTabs_AreSavedWithTheirEditorIds_AndComeBack() => WpfTestHost.RunAsync(async () =>
	{
		string root;

		await using (StudioHarness first = await StartAsync())
		{
			_ = await OpenTableAsync(first);
			_ = await OpenCodeAsync(first);

			root = await first.StopAsync();
		}

		using JsonDocument saved = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, ".tide", "state", TabsState.FileName)));
		string?[] ids = [.. saved.RootElement.EnumerateObject().First(static property => property.Name.Equals("tabs", StringComparison.OrdinalIgnoreCase)).Value.EnumerateArray()
			.Select(static tab => tab.EnumerateObject().FirstOrDefault(static property => property.Name.Equals("editorId", StringComparison.OrdinalIgnoreCase)).Value.GetString())];

		CollectionAssert.IsSubsetOf(new[] { IrisScriptLanguage.StringTableEditorId, TextStudioEditor.Id }, ids.Where(static id => id is not null).ToArray(), "Both tabs of the file are listed.");

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		var documents = second.Services.GetRequiredService<DocumentSession>();
		string[] restored = [.. documents.Layout.FindTabs(DocumentUri.FromLocalPath(EnglishPath(second))).Select(static tab => DocumentSession.EditorOf(tab)!.EditorId)];

		CollectionAssert.AreEquivalent(new[] { IrisScriptLanguage.StringTableEditorId, TextStudioEditor.Id }, restored);

		// The code view was the active tab of the file when the project closed, and it is the one that comes back active, not the first tab of the file.
		Assert.AreEqual(TextStudioEditor.Id, DocumentSession.EditorOf(documents.Layout.ActiveTab!)!.EditorId);
	});

	[TestMethod]
	public void ClosingTheTable_LeavesTheTextView_WithItsDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, EditorTab tab) = await OpenTableAsync(studio);
		ScriptEditorView code = await OpenCodeAsync(studio);

		table.ViewModel.Sections[0].Rows[0].Text = "Uno";

		_ = await documents.Closer.CloseAsync(tab);

		Assert.IsTrue(documents.IsModified(code.DocumentUri!), "The document lives on in the text view, with its change.");
		StringAssert.Contains(code.Editor.Text, "Uno");
	});

	[TestMethod]
	public void TheGrid_IsVirtualized_AndItsShortcutsBelongToTheGridOnly() => WpfTestHost.RunAsync(async () =>
	{
		string big = "[Strings]\r\n" + string.Join("\r\n", Enumerable.Range(0, 5000).Select(static i => "string " + i)) + "\r\n";

		await using StudioHarness studio = await StartAsync(big);

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		var view = (System.Windows.FrameworkElement)table.Element;

		view.Measure(new System.Windows.Size(600, 400));
		view.Arrange(new System.Windows.Rect(0, 0, 600, 400));
		view.UpdateLayout();

		var grid = FindDescendant<System.Windows.Controls.DataGrid>(view);

		Assert.IsNotNull(grid, "The selected section shows a grid.");
		Assert.IsTrue(System.Windows.Controls.VirtualizingPanel.GetIsVirtualizing(grid));
		Assert.IsTrue(grid.EnableRowVirtualization);

		// Far fewer rows are realized than the table has.
		int realized = FindDescendants<System.Windows.Controls.DataGridRow>(grid).Count();

		Assert.IsTrue(realized < 200, $"{realized} rows were realized for 5000.");

		// The keys of the grid are bindings of its control, not of the studio: the arrows with Ctrl move between the tabs, Delete clears a string.
		var keys = view.InputBindings.OfType<System.Windows.Input.KeyBinding>().Select(static binding => (binding.Key, binding.Modifiers)).ToList();

		CollectionAssert.IsSubsetOf(
			new[] { (System.Windows.Input.Key.Left, System.Windows.Input.ModifierKeys.Control), (System.Windows.Input.Key.Right, System.Windows.Input.ModifierKeys.Control), (System.Windows.Input.Key.Delete, System.Windows.Input.ModifierKeys.None), (System.Windows.Input.Key.Delete, System.Windows.Input.ModifierKeys.Control) },
			keys);
		Assert.IsTrue(TombLib.Workbench.Wpf.Input.EditorKeyScope.GetIsEditor(view), "The grid counts as an editor for the key dispatch of the studio.");
	});

	private static T? FindDescendant<T>(System.Windows.DependencyObject root)
		where T : System.Windows.DependencyObject
		=> FindDescendants<T>(root).FirstOrDefault();

	private static IEnumerable<T> FindDescendants<T>(System.Windows.DependencyObject root)
		where T : System.Windows.DependencyObject
	{
		for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
		{
			System.Windows.DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in FindDescendants<T>(child))
				yield return inner;
		}
	}

	// The ids of the commands, spelled out here so the test fails when the id changes unnoticed.
	private static class DesignerCommandIdsForTests
	{
		public const string ViewCode = "view.code";
		public const string FormerViewCode = "irisScript.viewCode";
		public const string FormerOpenStringTable = "irisScript.openStringTable";
		public const string ViewDesigner = "view.designer";
	}

	[TestMethod]
	public void TheFilter_LetsThroughTheRowsWithThatTextIdOrHex_AndEveryRowComesBackWithoutIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		StringTableSectionViewModel section = table.ViewModel.Sections[0];

		Assert.AreEqual(2, section.RowsView.Cast<object>().Count());

		table.ViewModel.FilterText = "tw";

		CollectionAssert.AreEqual(new[] { "Two" }, section.RowsView.Cast<StringTableRowViewModel>().Select(static row => row.Text).ToArray(), "The text, case insensitive.");

		table.ViewModel.FilterText = "$0000";

		CollectionAssert.AreEqual(new[] { "One" }, section.RowsView.Cast<StringTableRowViewModel>().Select(static row => row.Text).ToArray(), "The hex id.");

		table.ViewModel.FilterText = "1";

		CollectionAssert.AreEqual(new[] { "Two" }, section.RowsView.Cast<StringTableRowViewModel>().Select(static row => row.Text).ToArray(), "The id.");

		table.ViewModel.ClearFilterCommand.Execute(null);

		Assert.AreEqual(2, section.RowsView.Cast<object>().Count());
	});

	[TestMethod]
	public void RevealingALine_SelectsTheRowOfThatLineInItsSection_AndAClearedFilterShowsIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);

		// The lines of the text: 0 comment, 1 [Strings], 2 One, 3 Two, 4 blank, 5 [PSXStrings], 6 Three, 7 [ExtraNG], 8 0: Zero.
		table.ViewModel.FilterText = "nothing matches";

		Assert.IsTrue(table.Reveal(6, 0));
		Assert.AreEqual("PSXStrings", table.ViewModel.SelectedSection!.Name);
		Assert.AreEqual("Three", table.ViewModel.SelectedSection.SelectedRow!.Text);
		Assert.AreEqual(string.Empty, table.ViewModel.FilterText);

		Assert.IsTrue(table.Reveal(8, 0));
		Assert.AreEqual("ExtraNG", table.ViewModel.SelectedSection.Name);

		Assert.IsFalse(table.Reveal(1, 0), "A section header holds no row.");
		Assert.IsFalse(table.Reveal(4, 0), "A blank line holds no row.");
	});

	[TestMethod]
	public void GoingToALineOfALanguageFile_OpensTheTableOnTheRowOfTheLine() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var navigation = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.Navigation.INavigationService>();

		bool went = await navigation.GoToAsync(TombIDE.ScriptingStudio.Navigation.NavigationTarget.ForPosition(EnglishPath(studio), 3, 0));
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var table = (StringTableEditor)documents.ActiveEditor!;

		Assert.IsTrue(went);
		Assert.AreEqual("Two", table.ViewModel.SelectedSection!.SelectedRow!.Text);
	});

	private static void RaiseKey(System.Windows.FrameworkElement target, System.Windows.Input.Key key)
	{
		using var source = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("key-test"));
		var args = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = System.Windows.UIElement.PreviewKeyDownEvent };

		target.RaiseEvent(args);
	}

	private static System.Windows.Controls.DataGrid Arrange(System.Windows.FrameworkElement view)
	{
		view.Measure(new System.Windows.Size(600, 400));
		view.Arrange(new System.Windows.Rect(0, 0, 600, 400));
		view.UpdateLayout();

		return FindDescendant<System.Windows.Controls.DataGrid>(view)!;
	}

	// Parity recheck P15: the string editor of WinForms had a Cut, Copy and Paste menu on its grid.
	[TestMethod]
	public void TheGrid_HasACutCopyPasteMenu_ThatActsOnTheRowUnderThePointer() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		var view = (System.Windows.FrameworkElement)table.Element;
		System.Windows.Controls.DataGrid grid = Arrange(view);

		Assert.IsNotNull(grid.ContextMenu, "The grid has a context menu.");

		System.Windows.Controls.MenuItem[] items = [.. grid.ContextMenu.Items.OfType<System.Windows.Controls.MenuItem>()];

		CollectionAssert.AreEqual(new System.Windows.Input.ICommand[] { System.Windows.Input.ApplicationCommands.Cut, System.Windows.Input.ApplicationCommands.Copy, System.Windows.Input.ApplicationCommands.Paste }, items.Select(static item => item.Command).ToArray());
		CollectionAssert.AreEqual(new[] { "Cut", "Copy", "Paste" }, items.Select(static item => item.Header?.ToString()).ToArray(), "The items have the texts of the studio, not the ones of the system.");
		Assert.IsTrue(items.All(item => ReferenceEquals(item.CommandTarget, view)), "The commands go to the view, which owns the clipboard of a whole cell.");

		// The start: the first section is shown and no row is selected, so the commands have nothing to act on.
		StringTableSectionViewModel section = table.ViewModel.Sections[0];

		table.ViewModel.SelectedSection = section;
		section.SelectedRow = null;

		Assert.IsFalse(System.Windows.Input.ApplicationCommands.Copy.CanExecute(null, view), "No row is selected.");

		// A press of the right button selects the row under the pointer, and the commands are available for it.
		System.Windows.Controls.DataGridRow row = FindDescendants<System.Windows.Controls.DataGridRow>(grid).Single(static candidate => candidate.Item is StringTableRowViewModel { Text: "Two" });

		// PreviewMouseRightButtonDown is a direct event: WPF raises it on each element of the route of PreviewMouseDown, so a press that starts in a cell of the row (as a real click does)
		// reaches the handler of the grid, while raising the button event on the row would reach the row only.
		System.Windows.Controls.DataGridCell cell = FindDescendants<System.Windows.Controls.DataGridCell>(row).First();
		var press = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Right)
		{
			RoutedEvent = System.Windows.UIElement.PreviewMouseDownEvent,
			Source = cell
		};

		cell.RaiseEvent(press);

		Assert.IsNotNull(section.SelectedRow, $"The row under the pointer is selected (handled: {press.Handled}; row selected: {row.IsSelected}; grid item: {grid.SelectedItem}).");
		Assert.AreEqual("Two", section.SelectedRow.Text);
		Assert.IsTrue(System.Windows.Input.ApplicationCommands.Copy.CanExecute(null, view));
		Assert.IsTrue(System.Windows.Input.ApplicationCommands.Cut.CanExecute(null, view));
	});

	// Review S-F: an undo that removes the last string, in a text that ends with a newline, selects the last row that is left.
	[TestMethod]
	public void UndoOfAnAddedString_SelectsTheLastRowThatIsLeft_ForATextThatEndsWithANewline() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, _) = await OpenTableAsync(studio);
		StringTableSectionViewModel extra = table.ViewModel.Sections[2];

		Assert.AreEqual("ExtraNG", extra.Name);

		table.ViewModel.SelectedSection = extra;
		table.ViewModel.AddStringCommand.Execute(null);

		Assert.AreEqual(2, extra.Rows.Count);

		table.ViewModel.SelectedSection = table.ViewModel.Sections[0];

		DocumentUri uri = DocumentUri.FromLocalPath(EnglishPath(studio));

		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(uri));

		Assert.AreEqual(1, extra.Rows.Count, "The undo took the string away.");
		Assert.AreEqual("ExtraNG", table.ViewModel.SelectedSection?.Name, "The undo shows the section that it changed.");
		Assert.AreEqual("Zero", table.ViewModel.SelectedSection?.SelectedRow?.Text, "And the last row that is left.");
	});

	// Review S-G: a press on the header or on the empty area opens no menu, a press on a row does.
	[TestMethod]
	public void APressOutsideTheRows_OpensNoMenu_AndAPressOnARowDoes() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		var view = (System.Windows.FrameworkElement)table.Element;
		System.Windows.Controls.DataGrid grid = Arrange(view);
		StringTableSectionViewModel section = table.ViewModel.Sections[0];

		table.ViewModel.SelectedSection = section;
		section.SelectedRow = section.Rows[0];

		PressRight(grid);

		Assert.IsTrue(OpenMenu(grid).Handled, "The menu does not open for a press outside the rows.");
		Assert.AreSame(section.Rows[0], section.SelectedRow, "And the selection stays.");
		Assert.IsFalse(OpenMenu(grid, isKeyboard: true).Handled, "A menu that the keyboard opens acts on the selected row.");

		System.Windows.Controls.DataGridRow row = FindDescendants<System.Windows.Controls.DataGridRow>(grid).Single(static candidate => candidate.Item is StringTableRowViewModel { Text: "Two" });

		System.Windows.Controls.DataGridCell cell = FindDescendants<System.Windows.Controls.DataGridCell>(row).First();

		PressRight(cell);

		Assert.IsFalse(OpenMenu(cell).Handled, "The menu opens for a press on a row.");
		Assert.AreEqual("Two", section.SelectedRow?.Text);
	});

	// A press of the right button as WPF raises it: the direct event of the button follows PreviewMouseDown along its route.
	private static void PressRight(System.Windows.FrameworkElement source)
	{
		var press = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Right)
		{
			RoutedEvent = System.Windows.UIElement.PreviewMouseDownEvent,
			Source = source
		};

		source.RaiseEvent(press);
	}

	// The opening of the context menu, which the framework raises from a press of the right button or the menu key.
	private static System.Windows.Controls.ContextMenuEventArgs OpenMenu(System.Windows.FrameworkElement source, bool isKeyboard = false)
	{
		// The constructor that the framework uses for the menu key and the press: the source, whether the menu opens, and the place of the pointer (-1 for the keyboard).
		System.Reflection.ConstructorInfo constructor = typeof(System.Windows.Controls.ContextMenuEventArgs)
			.GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
			.OrderByDescending(static candidate => candidate.GetParameters().Length)
			.First();
		var opening = constructor.Invoke(constructor.GetParameters().Length == 4 ? [source, true, isKeyboard ? -1.0 : 10.0, isKeyboard ? -1.0 : 10.0] : [source, true]) as System.Windows.Controls.ContextMenuEventArgs;

		Assert.IsNotNull(opening);

		source.RaiseEvent(opening);

		return opening;
	}

	[TestMethod]
	public void F2InTheGrid_StartsTheEditOfTheString_ThroughTheKeyHandlerOfTheView() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		var view = (System.Windows.FrameworkElement)table.Element;
		System.Windows.Controls.DataGrid grid = Arrange(view);

		table.ViewModel.SelectedSection!.SelectedRow = table.ViewModel.SelectedSection.Rows[0];
		view.UpdateLayout();

		Assert.IsNull(FindDescendant<System.Windows.Controls.TextBox>(grid), "No cell is in edit mode before the key.");

		RaiseKey(view, System.Windows.Input.Key.F2);
		view.UpdateLayout();

		Assert.IsNotNull(FindDescendant<System.Windows.Controls.TextBox>(grid), "F2 put the cell of the string in edit mode.");
	});

	[TestMethod]
	public void ARevealedRow_IsScrolledIntoView_AndAJumpThatDidNotAskToActivateLeavesTheFocusAlone() => WpfTestHost.RunAsync(async () =>
	{
		string big = "[Strings]\r\n" + string.Join("\r\n", Enumerable.Range(0, 3000).Select(static i => "string " + i)) + "\r\n";

		await using StudioHarness studio = await StartAsync(big);

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		var view = (System.Windows.FrameworkElement)table.Element;
		System.Windows.Controls.DataGrid grid = Arrange(view);

		// The text line 2900 is the row 2899 (line 0 is the header).
		Assert.IsTrue(table.Reveal(2900, 0, activate: false));

		await WpfTestHost.WaitUntilAsync(() =>
		{
			view.UpdateLayout();

			return grid.ItemContainerGenerator.ContainerFromItem(table.ViewModel.SelectedSection!.Rows[2899]) is not null;
		}, "the revealed row is realized, so the grid scrolled to it");

		Assert.IsFalse(grid.IsKeyboardFocusWithin, "A jump that was not asked to activate did not take the keyboard focus.");
	});

	[TestMethod]
	public void ARowWithDiagnosticsOfTwoSeverities_TakesTheWorstByARanking_NotByTheEnumValue()
	{
		Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity? worst = SeverityRanking.Worst(
		[
			Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.None,
			Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Warning,
			Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Error,
			Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Hint
		]);

		Assert.AreEqual(Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Error, worst);
		Assert.AreEqual(Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Hint, SeverityRanking.Worst([Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.None, Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity.Hint]), "None is the least.");
		Assert.IsNull(SeverityRanking.Worst([]));
	}

	[TestMethod]
	public void TheRowCountOfASection_FollowsTheRows_WhenAStringIsAddedOrRemoved() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);

		StringTableSectionViewModel extra = table.ViewModel.Sections.Single(static section => section.Name == "ExtraNG");
		var changed = new List<string?>();

		extra.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
		table.ViewModel.SelectedSection = extra;

		int before = extra.RowCount;

		table.ViewModel.AddStringCommand.Execute(null);

		Assert.AreEqual(before + 1, extra.RowCount);
		CollectionAssert.Contains(changed, nameof(StringTableSectionViewModel.RowCount), "The list of sections is told that the count changed.");

		changed.Clear();
		table.ViewModel.RemoveLastStringCommand.Execute(null);

		Assert.AreEqual(before, extra.RowCount);
		CollectionAssert.Contains(changed, nameof(StringTableSectionViewModel.RowCount));
	});

	[TestMethod]
	public void TheAddAndRemoveButtons_HaveTheIconsOfTheIconLibrary_BesideTheirText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		(StringTableEditor table, _) = await OpenTableAsync(studio);
		table.ViewModel.SelectedSection = table.ViewModel.Sections.Single(static section => section.Name == "ExtraNG");

		var view = (System.Windows.FrameworkElement)table.Element;
		var window = new System.Windows.Window { Content = view, Width = 700, Height = 400 };

		window.Show();

		try
		{
			window.UpdateLayout();

			// An icon and its text share a panel inside the button; which panel lays them out (a stack or the spaced stack of the Toolkit) is not the contract.
			TombIDE.ScriptingStudio.Icons.SvgIconImage[] icons = [.. FindDescendants<System.Windows.Controls.Button>(view)
				.Select(static button => button.Content)
				.OfType<System.Windows.Controls.Panel>()
				.SelectMany(static panel => panel.Children.OfType<TombIDE.ScriptingStudio.Icons.SvgIconImage>())];

			CollectionAssert.AreEquivalent(new[] { "General/plus_math", "Misc/minus_math", "Misc/ide-script" }, icons.Select(static icon => icon.Icon).ToArray(), "Add and Remove each show an icon of TombLib.Icons, and so does the View Code button of the section list.");
			Assert.IsTrue(icons.All(static icon => icon.Source is not null), "The icons were loaded.");
		}
		finally
		{
			window.Content = null;
			window.Close();
		}

		await Task.CompletedTask;
	});
}
