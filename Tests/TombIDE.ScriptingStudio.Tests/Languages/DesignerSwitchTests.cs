using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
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
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The way between the two views of a file that has a designer (owner feedback round 6, F84): View Code and View Designer in the File Explorer, the View menu and the tab menu, the
/// button of the designer and the strip above the text, the shortcut table, a rename that moves a file into a language with a designer or out of it, and a big file that is classified
/// off the UI thread.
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
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Moving.lua"), English);
		});

	private static string PathOf(StudioHarness studio, string name)
		=> Path.Combine(studio.ScriptFolder, name);

	private static IStudioEditor EditorOf(EditorTab? tab)
		=> DocumentSession.EditorOf(tab) ?? throw new InvalidOperationException("The tab has no editor.");

	private static ScriptEditorView ViewOf(EditorTab? tab)
		=> DocumentSession.GetView(tab) ?? throw new InvalidOperationException("The tab has no text view.");

	private static EditorTab ActiveTab(DocumentSession documents)
		=> documents.Layout.ActiveTab ?? throw new InvalidOperationException("No tab is active.");

	private static async Task<EditorTab> OpenAsync(DocumentSession documents, string path, string? editorId = null)
		=> await documents.OpenAsync(path, editorId: editorId) ?? throw new InvalidOperationException($"{path} did not open.");

	private static async Task<(StringTableEditor Table, EditorTab Tab)> OpenTableAsync(StudioHarness studio)
	{
		EditorTab tab = await OpenAsync(studio.Services.GetRequiredService<DocumentSession>(), PathOf(studio, "English.txt"));

		return ((StringTableEditor)EditorOf(tab), tab);
	}

	[TestMethod]
	public void TheExplorerMenu_ShowsViewCodeAndViewDesigner_ForAFileWithADesigner_AndNotForAPlainFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var surfaces = studio.Services.GetRequiredService<StudioSurfaceHost>();

		await WpfTestHost.WaitUntilAsync(() => explorer.Controller.RowCount >= 3, "the tree is read");

		// A language file: the file is read in the background, and the entries show when its answer is there.
		explorer.Controller.SelectKeys([PathOf(studio, "English.txt")]);
		commands.RaiseCommandStateChanged();

		await WpfTestHost.WaitUntilAsync(() => commands.CanRun(StudioCommandIds.ExplorerViewCode), "the language file is classified and the entry shows");

		Assert.IsTrue(commands.CanRun(StudioCommandIds.ExplorerViewDesigner));
		CollectionAssert.IsSubsetOf(new[] { "View Code", "View Designer" }, OpenedMenu(surfaces));

		// A plain text file has no designer: neither entry is offered, in the commands or in the menu.
		explorer.Controller.SelectKeys([PathOf(studio, "Plain.txt")]);
		commands.RaiseCommandStateChanged();

		Assert.IsNull(await documents.FindDesignerAsync(PathOf(studio, "Plain.txt")));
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
		commands.RaiseCommandStateChanged();

		await WpfTestHost.WaitUntilAsync(() => commands.CanRun(StudioCommandIds.ExplorerViewCode), "the language file is classified");

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ExplorerViewCode))).Outcome);
		Assert.AreEqual(TextStudioEditor.Id, EditorOf(documents.Layout.ActiveTab).EditorId, "View Code opens the text editor of a file that was not open.");

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.ExplorerViewDesigner))).Outcome);
		Assert.AreEqual(IrisScriptLanguage.StringTableEditorId, EditorOf(documents.Layout.ActiveTab).EditorId);
		Assert.AreEqual(2, documents.Layout.FindTabs(ActiveTab(documents).DocumentUri).Count, "Both views of the file are open, side by side.");
	});

	[TestMethod]
	public void ABigLanguageFile_IsReadOffTheUiThread_AndATextTooBigToBeATableIsNeverRead() => WpfTestHost.RunAsync(async () =>
	{
		string big = "[Strings]\r\n" + string.Join("\r\n", Enumerable.Range(0, 60000).Select(static i => "string number " + i)) + "\r\n";
		string huge = new('x', 5 * 1024 * 1024);

		await using StudioHarness studio = await StudioHarness.StartAsync(seed: studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Big.txt"), big);
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Huge.txt"), huge);
		});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		int answers = 0;

		documents.DesignerAnswersChanged += (_, _) => answers++;

		// The question returns at once with no answer, and the file is classified in the background: the answer arrives as an event, and then the same question has it.
		Assert.IsNull(documents.FindDesigner(PathOf(studio, "Big.txt")), "The first question reads nothing on the UI thread.");

		await WpfTestHost.WaitUntilAsync(() => answers > 0, "the answer arrives");

		Assert.IsNotNull(documents.FindDesigner(PathOf(studio, "Big.txt")));

		// A text of megabytes is no language file: no read, no event.
		answers = 0;

		Assert.IsNull(documents.FindDesigner(PathOf(studio, "Huge.txt")));
		Assert.IsNull(await documents.FindDesignerAsync(PathOf(studio, "Huge.txt")));
		Assert.AreEqual(0, answers);
	});

	[TestMethod]
	public void ALanguageFileWhoseFirstSectionFollowsALongComment_IsStillFoundByItsContent() => WpfTestHost.RunAsync(async () =>
	{
		// The check of the string table decides at the first section header, wherever it is, so the classification cannot stop at the first kilobytes of the file.
		string commented = string.Join("\r\n", Enumerable.Range(0, 2000).Select(static i => "; a long comment line number " + i)) + "\r\n[Strings]\r\nOne\r\n";

		Assert.IsTrue(commented.IndexOf("[Strings]", StringComparison.Ordinal) > 32 * 1024, "The header is far beyond the head of the file.");

		await using StudioHarness studio = await StudioHarness.StartAsync(seed: studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Commented.txt"), commented);
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Notes.txt"), string.Join("\r\n", Enumerable.Range(0, 2000).Select(static i => "a line of notes number " + i)) + "\r\n");
		});

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.IsNotNull(await documents.FindDesignerAsync(PathOf(studio, "Commented.txt")));
		Assert.IsNull(await documents.FindDesignerAsync(PathOf(studio, "Notes.txt")), "A text with no section header is no table.");
	});

	[TestMethod]
	public void TheViewMenuAndTheTabMenu_OfferTheOtherView_OfThePlaceTheUserIsIn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		CollectionAssert.IsSubsetOf(new[] { StudioCommandIds.ViewCode, StudioCommandIds.ViewDesigner }, TabCommands.ContextMenuCommandIds.ToArray(), "The tab menu lists both.");

		// A string table in front: View Code, not View Designer. The id that the IrisScript module gave the command is a former id of it in the catalog.
		_ = await OpenTableAsync(studio);

		Assert.IsTrue(commands.CanRun(StudioCommandIds.ViewCode));
		Assert.IsFalse(commands.CanRun(StudioCommandIds.ViewDesigner));
		Assert.IsTrue(commands.CanRun("irisScript.viewCode"), "The command catalog finds the command by its former id.");

		// The text of that file in front: View Designer, not View Code.
		_ = await OpenAsync(documents, PathOf(studio, "English.txt"), TextStudioEditor.Id);

		Assert.IsFalse(commands.CanRun(StudioCommandIds.ViewCode));
		Assert.IsTrue(commands.CanRun(StudioCommandIds.ViewDesigner));
		Assert.IsTrue(commands.CanRun("irisScript.openStringTable"));

		// A plain file in front: neither.
		_ = await OpenAsync(documents, PathOf(studio, "Plain.txt"));

		Assert.IsFalse(commands.CanRun(StudioCommandIds.ViewCode));
		Assert.IsFalse(commands.CanRun(StudioCommandIds.ViewDesigner));
	});

	[TestMethod]
	public void BothCommands_AreInTheShortcutTable_WithNoDefaultKey_AndKeepTheKeysSavedUnderTheFormerIds() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		foreach ((string id, string former) in new[] { (StudioCommandIds.ViewCode, "irisScript.viewCode"), (StudioCommandIds.ViewDesigner, "irisScript.openStringTable") })
		{
			var descriptor = keys.Descriptors.SingleOrDefault(candidate => candidate.CommandId == id);

			Assert.IsNotNull(descriptor, $"{id} is declared, so the shortcut table lists it and a user can bind it.");
			Assert.AreEqual(0, descriptor.DefaultBindings.Count, $"{id} has no default key.");
			CollectionAssert.AreEqual(new[] { former }, descriptor.FormerCommandIds.ToArray(), "An override saved under the former id binds the command.");
		}
	});

	[TestMethod]
	public void TheButtonOfTheDesigner_OpensTheCodeView_AndTheButtonAboveTheText_BringsTheDesignerBackWithTheUnsavedText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		(StringTableEditor table, EditorTab tableTab) = await OpenTableAsync(studio);

		WpfTestHost.Flush();

		// The designer has the button in the footer of its section list: Kind Code, with the label of the command.
		ViewSwitchButton toCode = FindLogical<ViewSwitchButton>(table.Element).Single();

		Assert.AreEqual(EditorViewKind.Code, toCode.Kind);
		Assert.AreSame(table.ViewModel.ViewCodeCommand, toCode.Command, $"The footer button runs the View Code command of the table ({BindingOperations.GetBindingExpression(toCode, ViewSwitchButton.CommandProperty)?.Status}).");
		Assert.AreEqual("View Code", AutomationProperties.GetName(FindLogical<Button>(toCode).Single()));

		// A click on it opens the text editor of the same file, beside the designer.
		Click(toCode);
		await WpfTestHost.WaitUntilAsync(() => documents.Layout.FindTabs(tableTab.DocumentUri).Count == 2, "the code view opens");

		EditorTab codeTab = documents.Layout.FindTabs(tableTab.DocumentUri).Single(static tab => DocumentSession.GetView(tab) is not null);

		Assert.AreEqual(TextStudioEditor.Id, EditorOf(codeTab).EditorId);
		Assert.AreNotSame(tableTab.Group, codeTab.Group);

		WpfTestHost.Flush();

		// The text editor of a file that has a designer shows the way back above the text: Kind Designer, with the command of the strip.
		var host = (EditorViewSwitchHost)EditorOf(codeTab).Element;
		ViewSwitchButton toDesigner = FindLogical<ViewSwitchButton>(host).Single();

		Assert.IsTrue(host.ViewModel.IsDesignerAvailable, "A language file has a designer.");
		Assert.AreEqual(EditorViewKind.Designer, toDesigner.Kind);
		Assert.AreSame(host.ViewModel.ViewDesignerCommand, toDesigner.Command, "The strip button runs the View Designer command of the host.");
		Assert.AreEqual("View Designer", AutomationProperties.GetName(FindLogical<Button>(toDesigner).Single()));

		// Close the designer, type in the code view without saving, then take the way back: the designer opens on the typed text, and no third tab appears.
		documents.Layout.Activate(codeTab);
		Assert.IsTrue((await documents.Closer.CloseAsync(tableTab)).Succeeded);
		Assert.AreEqual(1, documents.Layout.FindTabs(codeTab.DocumentUri).Count);

		ScriptEditorView code = ViewOf(codeTab);

		code.Editor.Document.Replace(code.Editor.Text.IndexOf("One", StringComparison.Ordinal), 3, "Typed");
		Assert.IsTrue(code.DocumentView.HasPendingEdits, "The text was typed a moment ago and is not published yet.");

		Click(toDesigner);
		await WpfTestHost.WaitUntilAsync(() => documents.Layout.FindTabs(codeTab.DocumentUri).Count == 2, "the designer opens again");

		var reopened = (StringTableEditor)EditorOf(documents.Layout.ActiveTab);

		Assert.AreEqual("Typed", reopened.ViewModel.Sections[0].Rows[0].Text, "The designer shows the unsaved text of the code view.");
		Assert.IsTrue(documents.IsModified(codeTab.DocumentUri), "The document stays unsaved.");

		// Both buttons again, with both views open: they find the views, open no more, and the text is kept.
		Click(toDesigner);
		Click(FindLogical<ViewSwitchButton>(reopened.Element).Single());
		await WpfTestHost.WaitUntilAsync(() => EditorOf(documents.Layout.ActiveTab).EditorId == TextStudioEditor.Id, "the code view comes to the front");

		Assert.AreEqual(2, documents.Layout.FindTabs(codeTab.DocumentUri).Count);
		StringAssert.Contains(ViewOf(documents.Layout.ActiveTab).Editor.Text, "Typed");
		Assert.IsTrue(documents.IsModified(codeTab.DocumentUri));
	});

	[TestMethod]
	public void TheStripAboveTheText_FollowsWhatTheTextIs_AndAPlainFileHasNone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab codeTab = await OpenAsync(documents, PathOf(studio, "English.txt"), TextStudioEditor.Id);
		var host = (EditorViewSwitchHost)EditorOf(codeTab).Element;
		ScriptEditorView code = ViewOf(codeTab);

		Assert.IsTrue(host.ViewModel.IsDesignerAvailable);

		// The text becomes a script: the strip goes once the text rests.
		code.Editor.Text = Plain;
		await WpfTestHost.WaitUntilAsync(() => !host.ViewModel.IsDesignerAvailable, "the strip goes with the language file");

		code.Editor.Text = English;
		await WpfTestHost.WaitUntilAsync(() => host.ViewModel.IsDesignerAvailable, "the strip comes back");

		// A file that is no language file: the strip is not offered.
		EditorTab plainTab = await OpenAsync(documents, PathOf(studio, "Plain.txt"));

		Assert.IsFalse(((EditorViewSwitchHost)EditorOf(plainTab).Element).ViewModel.IsDesignerAvailable);
	});

	[TestMethod]
	public void ARename_IntoALanguageWithADesigner_GivesTheStrip_AndARenameOutOfItTakesItAway() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		// A file with the text of a language file that no language of the project owns: there is a strip host, and it has no button to show.
		EditorTab tab = await OpenAsync(documents, PathOf(studio, "Moving.lua"));
		var host = (EditorViewSwitchHost)EditorOf(tab).Element;

		Assert.IsFalse(host.ViewModel.IsDesignerAvailable, "A Lua file has no designer.");

		// Renamed into the language: the same view takes the new binding, and the strip shows at once.
		Assert.IsTrue(await documents.RenameAsync(tab.DocumentUri, PathOf(studio, "Moved.txt")));
		WpfTestHost.Flush();

		Assert.IsTrue(host.ViewModel.IsDesignerAvailable, "A language file has a designer, whatever it was called before.");

		// Renamed out of it: the button goes with the binding, without a change of the text.
		Assert.IsTrue(await documents.RenameAsync(tab.DocumentUri, PathOf(studio, "Back.lua")));
		WpfTestHost.Flush();

		Assert.IsFalse(host.ViewModel.IsDesignerAvailable, "A Lua file has no designer again.");
	});

	private static string[] OpenedMenu(StudioSurfaceHost surfaces)
	{
		ContextMenu menu = surfaces.CreateContextMenu(static () => ExplorerCommands.ContextMenu) ?? throw new InvalidOperationException("The window has no surface yet.");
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

		if (new ButtonAutomationPeer(inner).GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke)
			throw new InvalidOperationException("The button cannot be invoked.");

		invoke.Invoke();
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
