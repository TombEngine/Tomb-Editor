using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Languages;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// A cell of the string table that the user is still typing in. Who asks decides what happens to it: a save that the user started commits it and leaves edit mode (as Enter does), every other
/// reader only looks at it (the box, its caret, its selection and its focus stay), and "Don't save" drops it.
/// </summary>
[TestClass]
public class OpenCellTests
{
	// A string table in a window that is not active, so no element has the keyboard focus, as when another application is in front.
	private sealed class ShownTable : IDisposable
	{
		private readonly Window _window;

		public ShownTable(StringTableEditor designer)
		{
			Designer = designer;
			_window = new Window { Content = designer.Element, Width = 640, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			_window.Show();
			WpfTestHost.Flush();
			_window.UpdateLayout();

			// The filter box stands for an element outside the grid, such as the code tab of another group.
			Other = (TextBox)((FrameworkElement)designer.Element).FindName("FilterBox");
			Grid = (DataGrid)((FrameworkElement)designer.Element).FindName("RowsGrid");
			Row = Grid.Items[1];
		}

		public StringTableEditor Designer { get; }

		public TextBox Other { get; }

		public DataGrid Grid { get; }

		public object Row { get; }

		public IInputElement? LogicalFocus
			=> FocusManager.GetFocusedElement(_window);

		public void SetLogicalFocus(IInputElement element)
			=> FocusManager.SetFocusedElement(_window, element);

		// The text cell of the second row goes into edit mode, and its box gets the text. The binding commits when the box loses the focus, which it does not do here.
		public TextBox BeginEdit(string text)
		{
			Grid.CurrentCell = new DataGridCellInfo(Row, Grid.Columns[^1]);

			Assert.IsTrue(Grid.BeginEdit(), "The cell is in edit mode.");
			WpfTestHost.Flush();

			var box = (TextBox)Grid.CurrentColumn.GetCellContent(Row);

			box.Text = text;

			return box;
		}

		public TextBox? Box
			=> Grid.CurrentColumn?.GetCellContent(Row) as TextBox;

		public bool IsEditing
			=> Box is not null;

		public void Dispose()
		{
			_window.Content = null;
			_window.Close();
		}
	}

	private static Task<StudioHarness> StartAsync(IMessageBoxService messages)
		=> StudioHarness.StartAsync(
			configure: services => services.AddSingleton(messages),
			seed: studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nOne\r\nTwo\r\n");
			});

	private static async Task<(DocumentSession Documents, EditorTab Table, StringTableEditor Designer, string Path, string Moved)> OpenTableAsync(StudioHarness studio)
	{
		await studio.Services.GetRequiredService<DocumentReloadService>().StopAsync(CancellationToken.None);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.ScriptFolder, "English.txt");
		EditorTab table = (await documents.OpenAsync(path))!;

		return (documents, table, (StringTableEditor)DocumentSession.EditorOf(table)!, path, Path.Combine(studio.ScriptFolder, "Moved.txt"));
	}

	private static string[] DraftTexts(StudioHarness studio)
		=> Directory.Exists(studio.DraftsFolder) ? [.. Directory.GetFiles(studio.DraftsFolder, "*", SearchOption.AllDirectories).Select(File.ReadAllText)] : [];

	// B: a cell that is open and holds the text of its row is clean.
	[TestMethod]
	public void AnOpenCellThatHoldsTheTextOfItsRow_IsClean_AndNothingAsksAboutIt() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StartAsync(messages);

		(DocumentSession documents, EditorTab table, StringTableEditor designer, _, _) = await OpenTableAsync(studio);

		using var shown = new ShownTable(designer);

		_ = shown.BeginEdit("Two");

		Assert.IsFalse(designer.HasPendingEdits);
		Assert.IsFalse(documents.IsModified(table.DocumentUri));
		Assert.AreEqual(0, documents.GetModifiedDocuments().Count);

		EditorTabCloseResult result = await documents.Closer.CloseAsync([table]);

		Assert.AreEqual(EditorTabCloseOutcome.Closed, result.Outcome);
		Assert.AreEqual(0, messages.Questions.Count, "No question for a cell that changed nothing.");
	});

	[TestMethod]
	public void AFollowWithAnUnchangedOpenCell_Proceeds() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new ScriptedMessageBox());

		(DocumentSession documents, EditorTab table, StringTableEditor designer, string path, string moved) = await OpenTableAsync(studio);

		using var shown = new ShownTable(designer);

		_ = shown.BeginEdit("Two");

		File.Move(path, moved);

		Assert.IsTrue(await documents.FollowRenameAsync(path, moved));
		Assert.IsNull(documents.Layout.FindTab(table.DocumentUri));
		Assert.IsNotNull(documents.Layout.FindTab(DocumentUri.FromLocalPath(moved)));
	});

	// B: a changed cell stops the follow and is kept, and the follow does not touch it (the same box, caret and selection).
	[TestMethod]
	public void AChangedOpenCell_StopsTheFollow_AndTheFollowLeavesTheBoxAsItIs() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		await using StudioHarness studio = await StartAsync(messages);

		(DocumentSession documents, EditorTab table, StringTableEditor designer, string path, string moved) = await OpenTableAsync(studio);

		using var shown = new ShownTable(designer);
		TextBox box = shown.BeginEdit("Typed in the cell");

		box.Select(2, 3);

		File.Move(path, moved);

		Assert.IsFalse(await documents.FollowRenameAsync(path, moved));
		Assert.AreSame(table, documents.Layout.FindTab(table.DocumentUri));
		Assert.AreSame(box, shown.Box, "The same box.");
		Assert.AreEqual("Typed in the cell", box.Text);
		Assert.AreEqual(2, box.SelectionStart);
		Assert.AreEqual(3, box.SelectionLength);
		Assert.AreEqual("Two", designer.ViewModel.Sections[0].Rows[1].Text, "Nothing was pushed to the row: the follow only looked.");

		await WpfTestHost.WaitUntilAsync(() => messages.Questions.Count == 1, "the message about the tab");
	});

	// B: the draft holds the text that the user typed in the open cell, and the box stays as it is.
	[TestMethod]
	public void TheDraft_HoldsTheTextOfTheOpenCell_AndTheBoxStaysAsItIs() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new ScriptedMessageBox());

		(DocumentSession documents, EditorTab table, StringTableEditor designer, _, _) = await OpenTableAsync(studio);

		using var shown = new ShownTable(designer);
		TextBox box = shown.BeginEdit("Typed in the cell");

		box.Select(2, 3);

		await studio.Services.GetRequiredService<DocumentDraftService>().StopAsync(CancellationToken.None);

		Assert.IsTrue(DraftTexts(studio).Any(static text => text.Contains("Typed in the cell", StringComparison.Ordinal)), "The draft holds the typed text.");
		Assert.AreSame(box, shown.Box, "The same box.");
		Assert.AreEqual(2, box.SelectionStart);
		Assert.AreEqual(3, box.SelectionLength);
		Assert.IsTrue(documents.IsModified(table.DocumentUri));
	});

	// A: a save that the user starts commits the cell and leaves edit mode; no new edit starts.
	[TestMethod]
	public void SaveByTheUser_CommitsTheOpenCell_AndLeavesEditMode() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new ScriptedMessageBox());

		(DocumentSession documents, EditorTab table, StringTableEditor designer, string path, _) = await OpenTableAsync(studio);

		using var shown = new ShownTable(designer);

		_ = shown.BeginEdit("Typed in the cell");

		Assert.AreEqual(DocumentSessionSaveOutcome.Saved, (await documents.SaveAsync(table.DocumentUri)).Outcome);
		Assert.IsFalse(shown.IsEditing, "The cell left edit mode, and no new edit started.");
		Assert.AreEqual("Typed in the cell", designer.ViewModel.Sections[0].Rows[1].Text);
		StringAssert.Contains(File.ReadAllText(path), "Typed in the cell");
		Assert.IsFalse(documents.IsModified(table.DocumentUri));
	});

	// A: Save All with a cell open in another group does not move the focus.
	[TestMethod]
	public void SaveAll_CommitsTheOpenCell_WithoutMovingTheFocus() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new ScriptedMessageBox());

		(DocumentSession documents, EditorTab table, StringTableEditor designer, string path, _) = await OpenTableAsync(studio);

		using var shown = new ShownTable(designer);

		_ = shown.BeginEdit("Typed in the cell");

		// The user went on to another element (the filter box stands for the code tab of another group), which left the cell open; the commit of the save must not take the focus back.
		shown.SetLogicalFocus(shown.Other);

		foreach (DocumentUri documentUri in documents.GetModifiedDocuments())
			_ = await documents.SaveAsync(documentUri);

		Assert.IsFalse(shown.IsEditing);
		StringAssert.Contains(File.ReadAllText(path), "Typed in the cell");
		Assert.AreSame(shown.Other, shown.LogicalFocus, "The focus stays where the user had it.");
		Assert.IsNotNull(table);
	});

	// C: "Don't save" drops the open cell, so nothing writes it later: no draft holds it, and the next start restores nothing.
	[TestMethod]
	public void ExitWithNo_DropsTheOpenCell_SoNoDraftHoldsIt() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StartAsync(messages);

		(DocumentSession documents, EditorTab table, StringTableEditor designer, _, _) = await OpenTableAsync(studio);

		using var shown = new ShownTable(designer);

		_ = shown.BeginEdit("Typed in the cell");

		Assert.IsTrue(await studio.Services.GetRequiredService<DocumentCloseConfirmation>().ConfirmAllAsync(documents, CancellationToken.None), "The exit may go on.");
		Assert.AreEqual(1, messages.Questions.Count);

		await studio.Services.GetRequiredService<DocumentDraftService>().StopAsync(CancellationToken.None);

		Assert.IsFalse(shown.IsEditing, "The cell is closed with the row value.");
		Assert.AreEqual("Two", designer.ViewModel.Sections[0].Rows[1].Text);
		Assert.IsFalse(documents.IsModified(table.DocumentUri), "The document is not modified.");
		Assert.IsFalse(DraftTexts(studio).Any(static text => text.Contains("Typed in the cell", StringComparison.Ordinal)), "No draft holds the text.");
	});

	// Closing one tab of a document while another stays: the text of the cell goes into the document through the view model, so the tab that stays has it.
	[TestMethod]
	public void ClosingTheDesignerWhileTheCodeTabStays_KeepsTheTextOfTheOpenCell() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StartAsync(messages);

		(DocumentSession documents, EditorTab table, StringTableEditor designer, string path, _) = await OpenTableAsync(studio);
		EditorTab code = (await documents.OpenAsync(path, editorId: TextStudioEditor.Id))!;

		using var shown = new ShownTable(designer);

		_ = shown.BeginEdit("Typed in the cell");

		EditorTabCloseResult result = await documents.Closer.CloseAsync([table]);

		Assert.AreEqual(EditorTabCloseOutcome.Closed, result.Outcome);
		Assert.AreEqual(0, messages.Questions.Count, "Another tab of the document stays, so nothing is asked.");

		await WpfTestHost.WaitUntilAsync(() => DocumentSession.GetView(code)!.Editor.Text.Contains("Typed in the cell", StringComparison.Ordinal), "the code tab to hold the text of the cell");

		Assert.IsTrue(documents.IsModified(code.DocumentUri));
	});
}
