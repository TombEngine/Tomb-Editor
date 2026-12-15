using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.QuickPick;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editing;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.StatusBar;

/// <summary>
/// The indentation of a document in the studio (owner feedback 2, Q3): the status bar item ("Spaces: 4", "Tab Size: 4") and its menu, the commands, the settings that seed a
/// new document, and the choice that reaches every editor of one document.
/// </summary>
[TestClass]
public class IndentationTests
{
	private const string TwoSpaces = "a\r\n  b\r\n    c\r\n  d\r\n    e\r\n";
	private const string Tabs = "a\r\n\tb\r\n\t\tc\r\n\td\r\n";

	private static Button ItemOf(StudioHarness studio)
		=> studio.Services.GetRequiredService<IndentationStatusContributor>().Button;

	private static void Seed(StudioHarness studio)
	{
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
		File.WriteAllText(Path.Combine(studio.Root, "Spaces.txt"), TwoSpaces);
		File.WriteAllText(Path.Combine(studio.Root, "Tabs.txt"), Tabs);
		File.WriteAllText(Path.Combine(studio.Root, "Plain.txt"), "one\r\ntwo\r\n");
	}

	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string name)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, name));

		return documents.ActiveView!;
	}

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	private static string[] Headers(ItemsControl menu)
		=> [.. menu.Items.OfType<MenuItem>().Select(static item => (string)item.Header)];

	[TestMethod]
	public void TheItem_IsAnIndentationSegmentOfTheRightZone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var bar = studio.Services.GetRequiredService<StatusBarService>();

		Assert.IsTrue(bar.Right.Any(static segment => segment.Id == "indentation"));
		Assert.AreSame(ItemOf(studio), bar.Right.Single(static segment => segment.Id == "indentation").Content);
	});

	[TestMethod]
	public void TheItem_NamesTheIndentationOfTheActiveDocument() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		Button item = ItemOf(studio);

		_ = await OpenAsync(studio, "Spaces.txt");

		Assert.AreEqual("Spaces: 2", item.Content);
		Assert.AreEqual(Visibility.Visible, item.Visibility);

		_ = await OpenAsync(studio, "Tabs.txt");

		Assert.AreEqual("Tab Size: 4", item.Content, "A tab character is as wide as the size says.");

		_ = await OpenAsync(studio, "Plain.txt");

		Assert.AreEqual("Tab Size: 4", item.Content, "The text shows nothing, so the settings apply: a tab of four columns, as the old editors did.");
		StringAssert.Contains((string)item.ToolTip, "settings");
	});

	[TestMethod]
	public void TheTooltip_SaysWhyTheSettingsApply_ATextThatShowsNothing_OrADetectionThatIsOff() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		Button item = ItemOf(studio);

		_ = await OpenAsync(studio, "Plain.txt");

		StringAssert.Contains((string)item.ToolTip, "shows no indentation", "The text was read and shows none.");

		_ = await studio.Services.GetRequiredService<ISettings>().SetValueAsync(EditorSettings.DetectIndentation, false);
		await Task.Yield();

		_ = await OpenAsync(studio, "Spaces.txt");

		StringAssert.Contains((string)item.ToolTip, "detection", "The text was not read, and the tooltip must not say that it shows nothing.");
		Assert.IsFalse(((string)item.ToolTip).Contains("shows no indentation", StringComparison.Ordinal));
	});

	[TestMethod]
	public void TheItem_Collapses_WhenNoEditorIsOpen() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		_ = await studio.Services.GetRequiredService<DocumentSession>().Closer.CloseAllAsync();

		Assert.AreEqual(Visibility.Collapsed, ItemOf(studio).Visibility);
	});

	[TestMethod]
	public void TheMenu_HasTheSixEntries_AndMarksWhatTheEditorDoes() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Spaces.txt");
		ContextMenu menu = studio.Services.GetRequiredService<IndentationMenu>().Create(view, ItemOf(studio));
		MenuItem[] items = [.. menu.Items.OfType<MenuItem>()];

		CollectionAssert.AreEqual(
			new[] { "Indent Using Spaces", "Indent Using Tabs", "Change Tab Size", "Detect Indentation from Content", "Convert Indentation to Spaces", "Convert Indentation to Tabs" },
			Headers(menu));

		// The theme draws a check mark only for an item that can be checked.
		Assert.IsTrue(items[0].IsCheckable && items[1].IsCheckable && items[2].Items.OfType<MenuItem>().All(static size => size.IsCheckable));
		Assert.IsFalse(items[4].IsCheckable, "A command has no check mark.");
		Assert.IsTrue(items[0].IsChecked);
		Assert.IsFalse(items[1].IsChecked);
		CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5", "6", "7", "8" }, Headers(items[2]));
		Assert.IsTrue(items[2].Items.OfType<MenuItem>().Single(static size => (string)size.Header == "2").IsChecked);
	});

	[TestMethod]
	public void AnEntryOfTheMenu_ChangesTheEditor_AndTheItemFollows() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Spaces.txt");
		var menus = studio.Services.GetRequiredService<IndentationMenu>();
		MenuItem Entry(int index) => menus.Create(view, ItemOf(studio)).Items.OfType<MenuItem>().ElementAt(index);
		void Click(MenuItem item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

		Click(Entry(1));

		Assert.IsFalse(view.Indentation.InsertSpaces);
		Assert.AreEqual("Tab Size: 2", ItemOf(studio).Content);
		Assert.AreEqual(ScriptIndentationSource.Chosen, view.Indentation.Source);
		Assert.AreEqual(TwoSpaces.Replace("\r\n", "\n"), view.Editor.Text.Replace("\r\n", "\n"), "Indent Using Tabs leaves the text alone.");

		Click(Entry(2).Items.OfType<MenuItem>().Single(static size => (string)size.Header == "8"));

		Assert.AreEqual("Tab Size: 8", ItemOf(studio).Content);

		Click(Entry(0));

		Assert.AreEqual("Spaces: 8", ItemOf(studio).Content);

		Click(Entry(3));

		Assert.AreEqual("Spaces: 2", ItemOf(studio).Content, "Detect Indentation reads the text again, and drops the choice.");
		Assert.AreEqual(ScriptIndentationSource.Detected, view.Indentation.Source);
	});

	[TestMethod]
	public void TheConversions_ChangeTheText_InOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Tabs.txt");
		string original = view.Editor.Text;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.DocumentConvertIndentationToSpaces));
		Assert.AreEqual("a\r\n    b\r\n        c\r\n    d\r\n", view.Editor.Text);
		Assert.AreEqual("Spaces: 4", ItemOf(studio).Content);

		view.Editor.Undo();

		Assert.AreEqual(original, view.Editor.Text);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.DocumentConvertIndentationToSpaces));
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.DocumentConvertIndentationToTabs));
		Assert.AreEqual("a\r\n\tb\r\n\t\tc\r\n\td\r\n", view.Editor.Text);
		Assert.AreEqual("Tab Size: 4", ItemOf(studio).Content);
	});

	[TestMethod]
	public void ChangeTabSize_OpensAQuickPickOfOneToEight_MarksTheCurrentSize_AndAcceptingOneKeepsTheStyle() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Spaces.txt");
		var palette = studio.Provider.GetRequiredService<PaletteHost>();

		Dictionary<string, QuickPickItem> Items()
			=> palette.Controller.State.Rows.Where(static row => row.Item is not null).ToDictionary(static row => row.Item!.Key, static row => row.Item!);

		Assert.AreEqual(2, view.Indentation.Size);
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.DocumentChangeTabSize));
		Assert.IsTrue(palette.IsOpen, "The command opens the palette, not the menu of the status item.");
		Assert.AreEqual(PaletteModes.TabSize.Prefix, palette.Controller.State.Text);

		await WpfTestHost.WaitUntilAsync(() => Items().Count == 8, "the sizes");

		CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5", "6", "7", "8" }, Items().Values.Select(static item => item.Label).ToArray());
		Assert.AreEqual("current", Items()["2"].Description, "The size of the editor is marked.");
		Assert.IsNull(Items()["3"].Description);

		palette.Controller.SetText(PaletteModes.TabSize.Prefix + "6");
		await WpfTestHost.WaitUntilAsync(() => Items().Keys.SequenceEqual(["6"]), "the list to narrow to the size");

		Assert.IsTrue(await palette.Controller.AcceptAsync());
		await WpfTestHost.WaitUntilAsync(() => view.Indentation.Size == 6, "the size to change");

		Assert.IsTrue(view.Indentation.InsertSpaces, "The style stays.");
		Assert.AreEqual(ScriptIndentationSource.Chosen, view.Indentation.Source);
		Assert.AreEqual("Spaces: 6", ItemOf(studio).Content);
	});

	[TestMethod]
	public void TheTabSizeMode_ListsNothingWhileNoEditorIsOpen() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		_ = await studio.Services.GetRequiredService<DocumentSession>().Closer.CloseAllAsync();

		var provider = new TabSizeQuickPickProvider(
			studio.Services.GetRequiredService<DocumentSession>(),
			studio.Services.GetRequiredService<IndentationService>(),
			studio.Services.GetRequiredService<TombLib.WPF.Services.Abstract.ILocalizationService>());

		Assert.AreEqual(0, (await provider.GetItemsAsync(new QuickPickRequest(string.Empty, []))).Count);
		Assert.IsNull(provider.InitialActiveKey);
	});

	[TestMethod]
	public void TheEditorsOfOneFile_FollowAChoiceOfEither_AndANewEditorFollowsTheOnesThatAreOpen() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string path = Path.Combine(studio.Root, "Spaces.txt");

		// Two editors of the file: the first moves to a group of its own, and the file opens again in the group it left.
		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Plain.txt"));

		EditorTab first = (await documents.OpenAsync(path))!;
		EditorGroup original = first.Group!;

		_ = documents.Layout.MoveToNewGroup(first, original, EditorSplitDirection.Right);

		EditorTab second = (await documents.OpenAsync(path, original))!;
		ScriptEditorView firstView = DocumentSession.GetView(first)!;
		ScriptEditorView secondView = DocumentSession.GetView(second)!;

		Assert.AreNotSame(firstView, secondView);

		// A choice in one reaches the other.
		var indentation = studio.Services.GetRequiredService<IndentationService>();

		indentation.Use(firstView, insertSpaces: false, size: 7);

		Assert.IsFalse(secondView.Indentation.InsertSpaces);
		Assert.AreEqual(7, secondView.Indentation.Size);
		Assert.AreEqual(ScriptIndentationSource.Chosen, secondView.Indentation.Source);

		// The conversion of the text and the detection are shared too.
		indentation.Detect(secondView);

		Assert.IsTrue(firstView.Indentation.InsertSpaces, "The text shows two spaces, and the first editor follows the detection of the second.");
		Assert.AreEqual(2, firstView.Indentation.Size);

		// An editor that opens later takes what the editor of the file shows, not what its own text says.
		indentation.Use(secondView, insertSpaces: false, size: 5);

		_ = documents.Layout.MoveToNewGroup(second, original, EditorSplitDirection.Down);

		EditorTab third = (await documents.OpenAsync(path, original))!;
		ScriptEditorView thirdView = DocumentSession.GetView(third)!;

		Assert.AreNotSame(firstView, thirdView);
		Assert.AreNotSame(secondView, thirdView);
		Assert.IsFalse(thirdView.Indentation.InsertSpaces);
		Assert.AreEqual(5, thirdView.Indentation.Size);
		Assert.AreEqual(ScriptIndentationSource.Chosen, thirdView.Indentation.Source);
	});

	[TestMethod]
	public void TheCommands_ChangeTheStyleAndDetect_AndAreUnavailableWithoutAnEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Spaces.txt");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.DocumentIndentUsingTabs));
		Assert.IsFalse(view.Indentation.InsertSpaces);
		Assert.AreEqual(2, view.Indentation.Size, "The style changes and the size stays.");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.DocumentIndentUsingSpaces));
		Assert.IsTrue(view.Indentation.InsertSpaces);

		view.Indentation.Use(insertSpaces: false, size: 7);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.DocumentDetectIndentation));
		Assert.IsTrue(view.Indentation.InsertSpaces);
		Assert.AreEqual(2, view.Indentation.Size);

		_ = await studio.Services.GetRequiredService<DocumentSession>().Closer.CloseAllAsync();

		var host = studio.Provider.GetRequiredService<CommandHost>();

		foreach (string id in new[] { EditorCommandIds.DocumentIndentUsingSpaces, EditorCommandIds.DocumentIndentUsingTabs, EditorCommandIds.DocumentChangeTabSize, EditorCommandIds.DocumentDetectIndentation, EditorCommandIds.DocumentConvertIndentationToSpaces, EditorCommandIds.DocumentConvertIndentationToTabs })
			Assert.IsFalse(host.CanRun(id), $"{id} needs an editor.");
	});

	[TestMethod]
	public void TheSettings_SeedANewDocumentThatShowsNoIndentation_AndNotOneThatShowsIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await settings.SetValueAsync(EditorSettings.InsertSpaces, true);
		_ = await settings.SetValueAsync(EditorSettings.TabSize, 3);
		await Task.Yield();

		_ = await OpenAsync(studio, "Plain.txt");

		Assert.AreEqual("Spaces: 3", ItemOf(studio).Content);

		_ = await OpenAsync(studio, "Spaces.txt");

		Assert.AreEqual("Spaces: 2", ItemOf(studio).Content, "The text shows two spaces: detection wins over the settings.");

		_ = await settings.SetValueAsync(EditorSettings.DetectIndentation, false);
		await Task.Yield();

		ScriptEditorView view = await OpenAsync(studio, "Tabs.txt");

		Assert.IsTrue(view.Indentation.InsertSpaces);
		Assert.AreEqual(3, view.Indentation.Size, "Without detection every document takes the settings.");
	});

	[TestMethod]
	public void TheEditorConfigOfTheProject_WinsOverTheText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		File.WriteAllText(Path.Combine(studio.Root, ".editorconfig"), "root = true\r\n[*.txt]\r\nindent_style = tab\r\nindent_size = 6\r\n");

		ScriptEditorView view = await OpenAsync(studio, "Spaces.txt");

		Assert.IsFalse(view.Indentation.InsertSpaces);
		Assert.AreEqual(6, view.Indentation.Size);
		Assert.AreEqual(ScriptIndentationSource.EditorConfig, view.Indentation.Source);
		StringAssert.Contains((string)ItemOf(studio).ToolTip, ".editorconfig");
	});

	[TestMethod]
	public void TheIndentationOfTheEditor_ReachesTheFormatterAndTheTabKey() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		ScriptEditorView view = await OpenAsync(studio, "Plain.txt");

		view.Indentation.Use(insertSpaces: true, size: 5);

		Assert.IsTrue(view.Editor.Options.ConvertTabsToSpaces);
		Assert.AreEqual(5, view.Editor.Options.IndentationSize);
	});
}
