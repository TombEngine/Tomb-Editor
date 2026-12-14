using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The behavior of the tabs (plan T47f): the close rules through the closer, pinned tabs, Ctrl+Tab in the order of use, and the tab menu.
/// </summary>
[TestClass]
public class TabTests
{
	private static string[] Titles(DocumentSession documents)
		=> [.. documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(DocumentSession.GetTitle)];

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	// The script (opened by the start), then A, B, C and D in the project folder, in the active group; D is the shown tab.
	private static async Task<(StudioHarness Studio, DocumentSession Documents, EditorTab[] Tabs)> StartWithFourFilesAsync(Action<IServiceCollection>? configure = null)
	{
		StudioHarness studio = await StudioHarness.StartAsync(configure: configure);
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var tabs = new List<EditorTab> { documents.Layout.ActiveTab! };

		foreach (string name in new[] { "A.txt", "B.txt", "C.txt", "D.txt" })
		{
			string path = Path.Combine(studio.Root, name);

			await File.WriteAllTextAsync(path, name + "\r\n");
			tabs.Add((await documents.OpenAsync(path))!);
		}

		return (studio, documents, [.. tabs]);
	}

	[TestMethod]
	public void CloseOthers_LeavesTheActiveTabAndSparesThePinnedOnes() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		await using (studio)
		{
			documents.Layout.Pin(tabs[1]);
			documents.Layout.Activate(tabs[3]);

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabCloseOthers));

			CollectionAssert.AreEquivalent(new[] { "A.txt", "C.txt" }, Titles(documents), "The active tab stays, and so does the pinned one.");
			Assert.AreEqual("C.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));
		}
	});

	[TestMethod]
	public void CloseToTheRight_ClosesTheTabsAfterTheActiveOne() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		await using (studio)
		{
			documents.Layout.Activate(tabs[2]);

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabCloseToTheRight));

			CollectionAssert.AreEqual(new[] { "Script.txt", "A.txt", "B.txt" }, Titles(documents));

			// The last tab has nothing to its right.
			Assert.IsFalse(studio.Provider.GetRequiredService<CommandHost>().CanRun(StudioCommandIds.TabCloseToTheRight));
		}
	});

	[TestMethod]
	public void CloseSaved_ClosesTheTabsWithoutUnsavedText_AndKeepsTheOthers() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		await using (studio)
		{
			DocumentSession.GetView(tabs[2])!.Editor.Document.Insert(0, "typed ");
			documents.Layout.Activate(tabs[4]);

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabCloseSaved));

			CollectionAssert.AreEqual(new[] { "B.txt" }, Titles(documents), "Only the tab with unsaved text is left, and nothing asked about it.");
		}
	});

	[TestMethod]
	public void EachCloseRule_AsksAboutAnUnsavedDocument_AndCancelKeepsItsTab() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Cancel, MessageBoxOutcome.No);

		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync(services => services.AddSingleton<IMessageBoxService>(messages));

		await using (studio)
		{
			DocumentSession.GetView(tabs[2])!.Editor.Document.Insert(0, "typed ");
			documents.Layout.Activate(tabs[4]);

			// Close Others meets the unsaved A.txt... B.txt: Cancel stops the rule at that tab (the tabs before it stay closed, the rest stay open).
			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabCloseOthers));

			Assert.AreEqual(1, messages.Questions.Count);
			StringAssert.Contains(messages.Questions[0].Message, "B.txt");
			Assert.IsTrue(Titles(documents).Contains("B.txt"), "Cancel keeps the tab that was asked about.");
			Assert.IsTrue(Titles(documents).Contains("D.txt"), "The active tab stays.");

			// The same rule again, answered No: the text is dropped with its tab.
			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabCloseOthers));
			Assert.AreEqual(2, messages.Questions.Count);
			CollectionAssert.AreEqual(new[] { "D.txt" }, Titles(documents));
		}
	});

	[TestMethod]
	public void PinnedTabsStandFirst_SurviveARestart_AndCloseAllLeavesThem() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness first, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		documents.Layout.Activate(tabs[3]);
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(first, StudioCommandIds.TabPin));

		Assert.IsTrue(tabs[3].IsPinned);
		Assert.AreEqual("C.txt", Titles(documents)[0], "A pinned tab moves to the front.");
		Assert.IsFalse(first.Provider.GetRequiredService<CommandHost>().CanRun(StudioCommandIds.TabPin), "It is pinned already.");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(first, StudioCommandIds.FileCloseAll));
		CollectionAssert.AreEqual(new[] { "C.txt" }, Titles(documents), "Close All spares the pinned tab.");

		string root = await first.StopAsync();

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		var restored = second.Services.GetRequiredService<DocumentSession>();
		EditorTab pinned = restored.Layout.Groups.SelectMany(static group => group.Tabs).Single();

		Assert.AreEqual("C.txt", DocumentSession.GetTitle(pinned));
		Assert.IsTrue(pinned.IsPinned, "The pinned tab survives a restart (tabs.json).");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(second, StudioCommandIds.TabUnpin));
		Assert.IsFalse(pinned.IsPinned);
	});

	[TestMethod]
	public void CloseOfThePinnedTab_IsUnavailableForTheKeyboardAndTheFileMenu_ButTheTabMenuStillClosesIt() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		await using (studio)
		{
			var commands = studio.Provider.GetRequiredService<CommandHost>();

			documents.Layout.Activate(tabs[3]);

			Assert.IsTrue(commands.CanRun(StudioCommandIds.FileClose), "An unpinned tab closes with Ctrl+W.");

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabPin));
			Assert.IsFalse(commands.CanRun(StudioCommandIds.FileClose), "Ctrl+W and File > Close leave a pinned tab.");
			Assert.IsTrue(commands.CanRun(StudioCommandIds.TabClose), "The tab menu still closes it.");

			_ = await RunAsync(studio, StudioCommandIds.FileClose);

			CollectionAssert.Contains(Titles(documents), "C.txt", "The pinned tab is still there.");

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabClose));
			CollectionAssert.DoesNotContain(Titles(documents), "C.txt", "The tab menu closed the pinned tab.");
		}
	});

	[TestMethod]
	public void TheTabsShowTheIconOfTheFile_AndAPinnedTabCannotBeClosedByItsOwnButton() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		await using (studio)
		{
			documents.Layout.Activate(tabs[3]);
			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabPin));
			WpfTestHost.Flush();

			LayoutDocument[] pages = [.. studio.View.Dock.Manager.Layout.Descendents().OfType<LayoutDocument>()];
			LayoutDocument pinned = pages.Single(static page => page.Title == "C.txt");
			LayoutDocument plain = pages.Single(static page => page.Title == "B.txt");

			Assert.AreSame(ExplorerIcons.GetFileIcon("C.txt"), pinned.IconSource, "The tab shows the icon of its file kind, as the Explorer row does.");
			Assert.AreSame(ExplorerIcons.GetFileIcon("B.txt"), plain.IconSource);
			Assert.IsFalse(pinned.CanClose, "A pinned tab has no close button, and its middle click closes nothing.");
			Assert.IsTrue(plain.CanClose);
		}
	});

	[TestMethod]
	public void TheTabMenu_OffersClose_NotTheKeyboardCommand()
	{
		CollectionAssert.Contains(TabCommands.ContextMenuCommandIds.ToArray(), StudioCommandIds.TabClose);
		CollectionAssert.DoesNotContain(TabCommands.ContextMenuCommandIds.ToArray(), StudioCommandIds.FileClose);
	}

	[TestMethod]
	public void CtrlTab_VisitsTheTabsInTheOrderTheyWereUsed() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		await using (studio)
		{
			// Use order, newest last: Script, A, B, C, D are opened in turn; then B and then A are used again.
			documents.Layout.Activate(tabs[3]);
			documents.Layout.Activate(tabs[2]);

			Assert.AreEqual("B.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

			// Ctrl+Tab shows the tab used before the active one (C), and again goes back (B): it alternates between the two latest tabs.
			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabRecent));
			Assert.AreEqual("C.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabRecent));
			Assert.AreEqual("B.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

			// Ctrl+Shift+Tab shows the tab used least recently.
			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabLeastRecent));
			Assert.AreEqual("Script.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

			var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

			StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.TabRecent) ?? string.Empty, "Tab");
			StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.TabLeastRecent) ?? string.Empty, "Shift");

			WorkbenchKeyBinding[] declared = [.. new TabKeyBindings().CreateKeyBindings(PrimaryModifierProfile.Windows)];

			Assert.IsTrue(declared.All(static binding => binding.Scope == KeyScope.Global), "They work from every pane.");
		}
	});

	// Parity recheck P27: the tab control of WinForms switched the tabs by position with Ctrl+PageDown and Ctrl+PageUp.
	[TestMethod]
	public void CtrlPageDownAndUp_VisitTheTabsInTheOrderOfTheStrip_AndWrapAtTheEnds() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		await using (studio)
		{
			documents.Layout.Activate(tabs[2]);

			Assert.AreEqual("B.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabNext));
			Assert.AreEqual("C.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabNext));
			Assert.AreEqual("D.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabNext));
			Assert.AreEqual("Script.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!), "After the last tab comes the first.");

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabPrevious));
			Assert.AreEqual("D.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!), "Before the first tab comes the last.");

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabPrevious));
			Assert.AreEqual("C.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

			var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

			Assert.AreEqual("Ctrl+PageDown", keys.GetDisplayText(StudioCommandIds.TabNext));
			Assert.AreEqual("Ctrl+PageUp", keys.GetDisplayText(StudioCommandIds.TabPrevious));
		}
	});

	// Parity recheck P28 (a drop for the panes of tools, which AvalonDock does not close by the middle button): the tabs of documents still close that way.
	[TestMethod]
	public void AMiddleClickOnTheTabOfADocument_ClosesIt() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		await using (studio)
		{
			AvalonDock.DockingManager manager = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.Workbench.Layouts.StudioLayoutService>().Dock!.Manager;

			manager.UpdateLayout();

			AvalonDock.Controls.LayoutDocumentTabItem item = FindTabItem(manager, "B.txt")
				?? throw new InvalidOperationException("The tab of B.txt has no header in the visual tree.");

			var press = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Middle)
			{
				RoutedEvent = System.Windows.Input.Mouse.MouseDownEvent,
				Source = item
			};

			item.RaiseEvent(press);

			await WpfTestHost.WaitUntilAsync(() => !Titles(documents).Contains("B.txt"), "the middle click to close the tab");

			CollectionAssert.AreEquivalent(new[] { "Script.txt", "A.txt", "C.txt", "D.txt" }, Titles(documents));
		}
	});

	// Parity recheck P12: the tooltip of a tab is the path of its file relative to the script folder, which tells same-named files apart.
	[TestMethod]
	public void TheTooltipOfATab_IsThePathRelativeToTheScriptFolder_AndTheFullPathOutsideIt() => WpfTestHost.RunAsync(async () =>
	{
		(StudioHarness studio, DocumentSession documents, EditorTab[] tabs) = await StartWithFourFilesAsync();

		await using (studio)
		{
			string deep = Path.Combine(studio.ScriptFolder, "Sub", "Deep.txt");

			_ = Directory.CreateDirectory(Path.GetDirectoryName(deep)!);
			await File.WriteAllTextAsync(deep, "deep\r\n");
			_ = await documents.OpenAsync(deep);

			AvalonDock.DockingManager manager = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.Workbench.Layouts.StudioLayoutService>().Dock!.Manager;

			manager.UpdateLayout();

			Assert.AreEqual(Path.Combine("Sub", "Deep.txt"), TabOf(FindTabItem(manager, "Deep.txt"))?.ToolTip, "A file of the script folder shows its relative path.");
			Assert.AreEqual("Script.txt", TabOf(FindTabItem(manager, "Script.txt"))?.ToolTip);
			Assert.AreEqual(tabs[1].DocumentUri.LocalPath, TabOf(FindTabItem(manager, "A.txt"))?.ToolTip, "A file outside the script folder shows its full path.");
		}
	});

	// The presenter of the library gives the header item its own template and binds the tooltip on the tab that holds it (the TabItem of the pane), so that is the element that shows it.
	private static System.Windows.Controls.TabItem? TabOf(System.Windows.DependencyObject? header)
	{
		for (System.Windows.DependencyObject? current = header; current is not null; current = System.Windows.Media.VisualTreeHelper.GetParent(current))
		{
			if (current is System.Windows.Controls.TabItem tab)
				return tab;
		}

		return null;
	}

	private static AvalonDock.Controls.LayoutDocumentTabItem? FindTabItem(System.Windows.DependencyObject root, string title)
	{
		for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
		{
			System.Windows.DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);

			if (child is AvalonDock.Controls.LayoutDocumentTabItem { Model: AvalonDock.Layout.LayoutContent { Title: { } text } } item && text == title)
				return item;

			if (FindTabItem(child, title) is { } found)
				return found;
		}

		return null;
	}

	[TestMethod]
	public void TheTabMenuKeepsTheWinFormsEntries_AndEveryEntryIsACommandOfTheStudio() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var text = new StudioCommandText(studio.Provider.GetRequiredService<TombLib.WPF.Services.Abstract.ILocalizationService>());

		IReadOnlyList<string> ids = TabCommands.ContextMenuCommandIds;

		// WinForms: Save, Close, Open Containing Folder (parity inventory 1d); the rules and the pin are new.
		CollectionAssert.IsSubsetOf(new[] { StudioCommandIds.FileSave, StudioCommandIds.TabClose, StudioCommandIds.TabOpenContainingFolder }, ids.ToArray());

		foreach (string id in ids)
		{
			Nickelony.Toolkit.Commands.CommandDescriptor command = commands.Catalog.Descriptors.Single(descriptor => descriptor.Id == id);

			Assert.IsNotNull(text.GetTitle(command), $"The title of {id} is missing from TombIDE.json.");
		}
	});

	[TestMethod]
	public void SaveSavesTheActiveTab_AndIsUnavailableWhileNothingIsUnsaved() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		string path = Path.Combine(studio.Root, "Notes.txt");
		EditorTab tab = (await documents.OpenAsync(path))!;

		Assert.IsFalse(commands.CanRun(StudioCommandIds.FileSave), "Nothing is unsaved.");

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");

		await WpfTestHost.WaitUntilAsync(() => commands.CanRun(StudioCommandIds.FileSave), "Save becomes available with the first change");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileSave));
		Assert.AreEqual("typed some notes\r\n", File.ReadAllText(path));
		Assert.IsFalse(commands.CanRun(StudioCommandIds.FileSave));
	});

	[TestMethod]
	public void OpenContainingFolderShowsTheFileOfTheActiveTab() => WpfTestHost.RunAsync(async () =>
	{
		var shell = new RecordingShell();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IFileShell>(shell));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Notes.txt");

		_ = await documents.OpenAsync(path);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.TabOpenContainingFolder));
		CollectionAssert.AreEqual(new[] { path }, shell.Opened);
	});

	private sealed class RecordingShell : IFileShell
	{
		public List<string> Opened { get; } = [];

		public void OpenContainingFolder(string path)
			=> Opened.Add(path);

		public void Open(string path)
			=> Opened.Add(path);
	}
}
