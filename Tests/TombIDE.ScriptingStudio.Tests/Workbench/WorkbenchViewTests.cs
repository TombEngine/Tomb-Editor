using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The workbench window as the application composes it: menu row, toolbar row, docking, status bar, the commands of the window and the
/// documents it shows.
/// </summary>
[TestClass]
public class WorkbenchViewTests
{
	[TestMethod]
	public void TheWorkbenchIsBuiltWithTheMenuTheToolbarRowTheDockAndTheStatusBar() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WorkbenchView view = studio.View;

		Assert.IsNotNull(view.Menu);
		Assert.IsNotNull(view.Toolbars);
		Assert.IsNotNull(view.Dock.Manager);
		Assert.AreEqual(WorkbenchFactory.ToolbarNames.Count, view.Toolbars.ToolBars.Count);
		Assert.IsTrue(view.ViewModel.IsToolbarVisible, "The toolbar row is on by default.");

		var viewMenu = view.Menu.Items.OfType<MenuItem>().Single(static item => MenuHeader.Of(item.Header) == "View");

		Assert.IsTrue(MenuHeader.ShownDeep(viewMenu).Any(static item => MenuHeader.Of(item.Header) == "Toolbar"), "View > Appearance > Toolbar is listed.");
	});

	[TestMethod]
	public void ViewToolbar_HidesAndShowsTheRowAndKeepsTheChoice() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var settings = studio.Services.GetRequiredService<ISettings>();

		CommandRunResult hidden = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewToolbar));
		WpfTestHost.Flush();

		Assert.AreEqual(CommandRunOutcome.Completed, hidden.Outcome, hidden.Message);
		Assert.IsFalse(studio.View.ViewModel.IsToolbarVisible);
		Assert.AreEqual(Visibility.Collapsed, studio.View.ToolbarHost.Visibility);
		Assert.IsFalse(settings.Get(StudioSettings.WorkbenchToolbarVisible));

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ViewToolbar));
		WpfTestHost.Flush();

		Assert.IsTrue(studio.View.ViewModel.IsToolbarVisible);
		Assert.AreEqual(Visibility.Visible, studio.View.ToolbarHost.Visibility);
	});

	[TestMethod]
	public void EveryCommandOfTheStudio_HasATitleInTheStringTable() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var text = new StudioCommandText(studio.Provider.GetRequiredService<TombLib.WPF.Services.Abstract.ILocalizationService>());

		foreach (CommandDescriptor command in commands.Catalog.Descriptors.Where(static command => command.Id.StartsWith("view.", StringComparison.Ordinal) || command.Id.StartsWith("navigation.", StringComparison.Ordinal)))
		{
			Assert.IsTrue(text.GetTitle(command) is not null || !string.IsNullOrEmpty(command.Title), $"The title of {command.Id} is missing from TombIDE.json.");
			Assert.IsNotNull(text.GetCategory(command), $"The category of {command.Id} is missing from TombIDE.json.");
		}
	});

	[TestMethod]
	public void OpeningAFile_ShowsItsEditorInATab() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		EditorTab? tab = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		Assert.IsNotNull(tab);
		Assert.AreEqual("Notes.txt", DocumentSession.GetTitle(tab));
		Assert.AreSame(tab, documents.Layout.ActiveTab);
		Assert.AreEqual("some notes\r\n", documents.ActiveView!.Editor.Text);

		// The same file opens once: a second open shows the tab that exists.
		EditorTab? again = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		Assert.AreSame(tab, again);
		// The main script opened at the start (an empty session), so the two files are the two tabs.
		Assert.AreEqual(2, documents.Layout.Groups.Sum(static group => group.Tabs.Count));
	});

	[TestMethod]
	public void TypingMakesTheTabModifiedAndSavingWritesTheFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		documents.ActiveView!.Editor.Document.Insert(0, "typed ");

		Assert.IsTrue(documents.IsModified(tab.DocumentUri));

		Assert.IsTrue((await documents.SaveAsync(tab.DocumentUri)).Succeeded);
		Assert.AreEqual("typed some notes\r\n", File.ReadAllText(path));
		Assert.IsFalse(documents.IsModified(tab.DocumentUri));
	});

	[TestMethod]
	public void ClosingAModifiedTab_AsksAndSavesOrDropsOrKeeps() => WpfTestHost.RunAsync(async () =>
	{
		var answers = new Queue<Nickelony.Toolkit.MessageBox.MessageBoxOutcome>(
		[
			Nickelony.Toolkit.MessageBox.MessageBoxOutcome.Cancel,
			Nickelony.Toolkit.MessageBox.MessageBoxOutcome.No,
			Nickelony.Toolkit.MessageBox.MessageBoxOutcome.Yes
		]);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(new ScriptedMessageBox(answers)));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		documents.ActiveView!.Editor.Document.Insert(0, "typed ");

		// Cancel keeps the tab.
		EditorTabCloseResult kept = await documents.Closer.CloseAsync(tab);

		Assert.AreEqual(EditorTabCloseOutcome.Declined, kept.Outcome);
		Assert.IsTrue(tab.IsOpen);

		// No drops the unsaved text with the tab; the file stays as it was, and the next open reads it again.
		EditorTabCloseResult dropped = await documents.Closer.CloseAsync(tab);

		Assert.IsTrue(dropped.Succeeded);
		Assert.AreEqual("some notes\r\n", File.ReadAllText(path));

		await WpfTestHost.WaitUntilAsync(() => !documents.IsModified(tab.DocumentUri), "the dropped text is released");

		EditorTab reopened = (await documents.OpenAsync(path))!;

		Assert.AreEqual("some notes\r\n", DocumentSession.GetView(reopened)!.Editor.Text);

		// Yes saves, then closes.
		DocumentSession.GetView(reopened)!.Editor.Document.Insert(0, "saved ");

		EditorTabCloseResult saved = await documents.Closer.CloseAsync(reopened);

		Assert.IsTrue(saved.Succeeded);
		Assert.AreEqual("saved some notes\r\n", File.ReadAllText(path));
	});

	[TestMethod]
	public void AFloatingWindow_IsGivenTheKeyboardOfTheHostOnce() => WpfTestHost.RunAsync(async () =>
	{
		var interop = new List<Window>();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton(new StudioDockOptions(interop.Add)));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;
		EditorTab second = (await documents.OpenAsync(Path.Combine(studio.Root, "Script", "Script.txt")))!;

		_ = documents.Layout.Float(second);

		await WpfTestHost.WaitUntilAsync(() => interop.Count > 0, "the floating window is attached");
		WpfTestHost.Flush();

		Assert.AreEqual(1, interop.Count, "The window is attached by one mechanism, so the interop is enabled once.");
		Assert.IsTrue(tab.IsOpen && second.IsOpen);
	});

	private sealed class ScriptedMessageBox(Queue<Nickelony.Toolkit.MessageBox.MessageBoxOutcome> answers) : IMessageBoxService
	{
		public Task<Nickelony.Toolkit.MessageBox.MessageBoxOutcome> ShowAsync(
			string message,
			string? caption = null,
			Nickelony.Toolkit.MessageBox.MessageBoxButtons buttons = Nickelony.Toolkit.MessageBox.MessageBoxButtons.OK,
			Nickelony.Toolkit.MessageBox.MessageBoxIcon icon = Nickelony.Toolkit.MessageBox.MessageBoxIcon.None,
			Nickelony.Toolkit.MessageBox.MessageBoxDefaultButton defaultButton = Nickelony.Toolkit.MessageBox.MessageBoxDefaultButton.None,
			CancellationToken cancellationToken = default)
			=> Task.FromResult(answers.Dequeue());

		public Task<TOutcome> ShowAsync<TOutcome>(
			string message,
			string? caption,
			Nickelony.Toolkit.MessageBox.MessageBoxIcon icon,
			IReadOnlyList<Nickelony.Toolkit.MessageBox.MessageBoxButton<TOutcome>> buttons,
			CancellationToken cancellationToken = default)
			where TOutcome : struct
			=> throw new NotSupportedException();

		public Task<Nickelony.Toolkit.MessageBox.MessageBoxPromptResult> PromptAsync(
			string message,
			string? caption = null,
			Nickelony.Toolkit.MessageBox.MessageBoxPromptOptions? prompt = null,
			Nickelony.Toolkit.MessageBox.MessageBoxIcon icon = Nickelony.Toolkit.MessageBox.MessageBoxIcon.Question,
			CancellationToken cancellationToken = default)
			=> throw new NotSupportedException();
	}
}
