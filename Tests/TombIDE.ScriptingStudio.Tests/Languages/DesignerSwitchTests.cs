using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Documents.ViewSwitch;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The way between the two views of a file that has a designer (owner feedback round 6, F83 and F84): View Code and View Designer in the File Explorer, the View menu and the tab menu, the
/// button of the designer and the button above the text, and the selected state and the counts of the section list of the string table.
/// </summary>
[TestClass]
public class DesignerSwitchTests
{
	private const string English = "; header comment\r\n[Strings]\r\nOne\r\nTwo\r\nThree\r\n\r\n[PSXStrings]\r\nFour\r\nFive\r\n[PCStrings]\r\nSix\r\n[ExtraNG]\r\n0: Zero\r\n1: One\r\n2: Two\r\n";
	private const string Plain = "[Level]\r\nName=Temple\r\n";

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(seed: static studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), English);
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Plain.txt"), Plain);
		});

	private static string PathOf(StudioHarness studio, string name)
		=> Path.Combine(studio.ScriptFolder, name);

	private static async Task<(StringTableEditor Table, EditorTab Tab)> OpenTableAsync(StudioHarness studio)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(PathOf(studio, "English.txt")))!;

		return ((StringTableEditor)DocumentSession.EditorOf(tab)!, tab);
	}

	[TestMethod]
	public void TheExplorerMenu_ShowsViewCodeAndViewDesigner_ForAFileWithADesigner_AndNotForAPlainFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var surfaces = studio.Services.GetRequiredService<StudioSurfaceHost>();

		await WpfTestHost.WaitUntilAsync(() => explorer.Controller.RowCount >= 3, "the tree is read");

		// A language file: both entries are in the catalog, supported and in the menu.
		explorer.Controller.SelectKeys([PathOf(studio, "English.txt")]);
		commands.RaiseCommandStateChanged();

		Assert.IsTrue(commands.CanRun(StudioCommandIds.ExplorerViewCode));
		Assert.IsTrue(commands.CanRun(StudioCommandIds.ExplorerViewDesigner));
		CollectionAssert.IsSubsetOf(new[] { "View Code", "View Designer" }, OpenedMenu(surfaces));

		// A plain text file has no designer: neither entry is offered, in the commands or in the menu.
		explorer.Controller.SelectKeys([PathOf(studio, "Plain.txt")]);
		commands.RaiseCommandStateChanged();

		Assert.IsFalse(commands.CanRun(StudioCommandIds.ExplorerViewCode));
		Assert.IsFalse(commands.CanRun(StudioCommandIds.ExplorerViewDesigner));
		CollectionAssert.DoesNotContain(OpenedMenu(surfaces), "View Code");
		CollectionAssert.DoesNotContain(OpenedMenu(surfaces), "View Designer");

		// The other entries of the menu are still there.
		CollectionAssert.Contains(OpenedMenu(surfaces), "Rename");
	});

	[TestMethod]
	public void TheExplorerEntries_OpenTheDesignerOrTheCodeOfTheSelectedFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		await WpfTestHost.WaitUntilAsync(() => explorer.Controller.RowCount >= 3, "the tree is read");

		explorer.Controller.SelectKeys([PathOf(studio, "English.txt")]);

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ExplorerViewCode))).Outcome);
		Assert.AreEqual(TextStudioEditor.Id, DocumentSession.EditorOf(documents.Layout.ActiveTab)!.EditorId, "View Code opens the text editor of a file that was not open.");

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ExplorerViewDesigner))).Outcome);
		Assert.AreEqual(IrisScriptLanguage.StringTableEditorId, DocumentSession.EditorOf(documents.Layout.ActiveTab)!.EditorId);
		Assert.AreEqual(2, documents.Layout.FindTabs(documents.Layout.ActiveTab!.DocumentUri).Count, "Both views of the file are open, side by side.");
	});

	[TestMethod]
	public void TheViewMenuAndTheTabMenu_OfferTheOtherView_OfThePlaceTheUserIsIn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		CollectionAssert.IsSubsetOf(new[] { StudioCommandIds.ViewCode, StudioCommandIds.ViewDesigner }, TabCommands.ContextMenuCommandIds.ToArray(), "The tab menu lists both.");

		// A string table in front: View Code, not View Designer. The id that the IrisScript module gave the command works still.
		_ = await OpenTableAsync(studio);

		Assert.IsTrue(commands.CanRun(StudioCommandIds.ViewCode));
		Assert.IsFalse(commands.CanRun(StudioCommandIds.ViewDesigner));
		Assert.IsTrue(commands.CanRun("irisScript.viewCode"), "A key that was bound to the former id keeps working.");

		// The text of that file in front: View Designer, not View Code.
		_ = await documents.OpenAsync(PathOf(studio, "English.txt"), editorId: TextStudioEditor.Id);

		Assert.IsFalse(commands.CanRun(StudioCommandIds.ViewCode));
		Assert.IsTrue(commands.CanRun(StudioCommandIds.ViewDesigner));
		Assert.IsTrue(commands.CanRun("irisScript.openStringTable"));

		// A plain file in front: neither.
		_ = await documents.OpenAsync(PathOf(studio, "Plain.txt"));

		Assert.IsFalse(commands.CanRun(StudioCommandIds.ViewCode));
		Assert.IsFalse(commands.CanRun(StudioCommandIds.ViewDesigner));
	});

	[TestMethod]
	public void TheButtonOfTheDesigner_OpensTheCodeView_AndTheButtonAboveTheText_BringsTheDesignerBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, EditorTab tableTab) = await OpenTableAsync(studio);

		WpfTestHost.Flush();

		// The designer has the button in the footer of its section list: Kind Code, with the label of the command.
		ViewSwitchButton toCode = FindLogical<ViewSwitchButton>(table.Element).Single();

		Assert.AreEqual(EditorViewKind.Code, toCode.Kind);
		Assert.AreSame(table.ViewModel.ViewCodeCommand, toCode.Command, $"The footer button runs the View Code command of the table: {toCode.Command?.GetType().Name ?? "null"}, context {toCode.DataContext?.GetType().Name ?? "null"}, {System.Windows.Data.BindingOperations.GetBindingExpression(toCode, ViewSwitchButton.CommandProperty)?.Status}.");
		Assert.AreEqual("View Code", AutomationProperties.GetName(FindLogical<Button>(toCode).Single()));

		// A click on it opens the text editor of the same file, beside the designer.
		Click(toCode);
		await WpfTestHost.WaitUntilAsync(() => documents.Layout.FindTabs(tableTab.DocumentUri).Count == 2, "the code view opens");

		EditorTab codeTab = documents.Layout.FindTabs(tableTab.DocumentUri).Single(static tab => DocumentSession.GetView(tab) is not null);

		Assert.AreEqual(TextStudioEditor.Id, DocumentSession.EditorOf(codeTab)!.EditorId);
		Assert.AreNotSame(tableTab.Group, codeTab.Group);

		WpfTestHost.Flush();

		// The text editor of a file that has a designer shows the way back above the text: Kind Designer, with the command of the strip.
		var host = (EditorViewSwitchHost)DocumentSession.EditorOf(codeTab)!.Element;
		ViewSwitchButton toDesigner = FindLogical<ViewSwitchButton>(host).Single();

		Assert.IsTrue(host.ViewModel.IsDesignerAvailable, "A language file has a designer.");
		Assert.AreEqual(EditorViewKind.Designer, toDesigner.Kind);
		Assert.AreSame(host.ViewModel.ViewDesignerCommand, toDesigner.Command, "The strip button runs the View Designer command of the host.");
		Assert.AreEqual("View Designer", AutomationProperties.GetName(FindLogical<Button>(toDesigner).Single()));

		// Close the designer, then take the way back: the designer opens again, and no third tab appears.
		documents.Layout.Activate(codeTab);
		Assert.IsTrue((await documents.Closer.CloseAsync(tableTab)).Succeeded);
		Assert.AreEqual(1, documents.Layout.FindTabs(codeTab.DocumentUri).Count);

		Click(toDesigner);
		await WpfTestHost.WaitUntilAsync(() => documents.Layout.FindTabs(codeTab.DocumentUri).Count == 2, "the designer opens again");

		Assert.AreEqual(IrisScriptLanguage.StringTableEditorId, DocumentSession.EditorOf(documents.Layout.ActiveTab)!.EditorId);

		// Both buttons again, with both views open: they find the views, and open no more.
		Click(toDesigner);
		Click(FindLogical<ViewSwitchButton>(((StringTableEditor)DocumentSession.EditorOf(documents.Layout.ActiveTab)!).Element).Single());
		await WpfTestHost.WaitUntilAsync(() => DocumentSession.EditorOf(documents.Layout.ActiveTab)!.EditorId == TextStudioEditor.Id, "the code view comes to the front");

		Assert.AreEqual(2, documents.Layout.FindTabs(codeTab.DocumentUri).Count);
	});

	[TestMethod]
	public void TheStripAboveTheText_FollowsWhatTheTextIs_AndAPlainFileHasNone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab codeTab = (await documents.OpenAsync(PathOf(studio, "English.txt"), editorId: TextStudioEditor.Id))!;
		var host = (EditorViewSwitchHost)DocumentSession.EditorOf(codeTab)!.Element;
		ScriptEditorView code = DocumentSession.GetView(codeTab)!;

		Assert.IsTrue(host.ViewModel.IsDesignerAvailable);

		// The text becomes a script: the strip goes once the text rests.
		code.Editor.Text = Plain;
		await WpfTestHost.WaitUntilAsync(() => !host.ViewModel.IsDesignerAvailable, "the strip goes with the language file");

		code.Editor.Text = English;
		await WpfTestHost.WaitUntilAsync(() => host.ViewModel.IsDesignerAvailable, "the strip comes back");

		// A file that is no language file: the strip is not offered.
		EditorTab plainTab = (await documents.OpenAsync(PathOf(studio, "Plain.txt")))!;

		Assert.IsFalse(((EditorViewSwitchHost)DocumentSession.EditorOf(plainTab)!.Element).ViewModel.IsDesignerAvailable);
	});

	private static string[] OpenedMenu(StudioSurfaceHost surfaces)
	{
		ContextMenu menu = surfaces.CreateContextMenu(static () => ExplorerCommands.ContextMenu)!;
		var anchor = new Border { Width = 10, Height = 10 };
		var window = new Window { Content = anchor, Width = 100, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			anchor.ContextMenu = menu;
			menu.PlacementTarget = anchor;
			menu.IsOpen = true;
			WpfTestHost.Flush();

			string[] headers = [.. menu.Items.OfType<MenuItem>().Where(static item => item.Visibility == Visibility.Visible).Select(static item => MenuHeader.Of(item.Header))];

			menu.IsOpen = false;

			return headers;
		}
		finally
		{
			window.Close();
		}
	}

	// A click on the button of the control, the way a mouse or a screen reader presses it.
	private static void Click(ViewSwitchButton button)
	{
		Button inner = FindLogical<Button>(button).Single();

		((IInvokeProvider)new ButtonAutomationPeer(inner).GetPattern(PatternInterface.Invoke)!).Invoke();
	}

	private static IEnumerable<T> FindLogical<T>(DependencyObject root)
		where T : DependencyObject
	{
		foreach (object child in LogicalTreeHelper.GetChildren(root))
		{
			if (child is not DependencyObject element)
				continue;

			if (element is T match)
				yield return match;

			foreach (T inner in FindLogical<T>(element))
				yield return inner;
		}
	}

}
