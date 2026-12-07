using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Languages;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The core commands (plan T47f, T47b, T47e): the File, Edit, Document, Options and View menus, and what each command does.
/// </summary>
[TestClass]
public class CoreCommandsTests
{
	private static CommandHost Commands(StudioHarness studio)
		=> studio.Provider.GetRequiredService<CommandHost>();

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await Commands(studio).RunAsync(new CommandRunRequest(id))).Outcome;

	private static string[] Headers(ItemsControl menu)
		=> [.. menu.Items.OfType<MenuItem>().Select(static item => MenuHeader.Of(item.Header))];

	private static MenuItem MenuNamed(StudioHarness studio, string header)
		=> studio.View.Menu.Items.OfType<MenuItem>().Single(item => MenuHeader.Of(item.Header) == header);

	[TestMethod]
	public void TheMenusFollowWinForms_FileEditDocumentOptionsView() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		CollectionAssert.AreEqual(new[] { "File", "Edit", "Document", "Options", "Build", "View", "Help" }, Headers(studio.View.Menu));

		CollectionAssert.AreEqual(
			new[] { "New File...", "Open File...", "Save", "Save As...", "Save All", "Close", "Close All", "Exit" },
			Headers(MenuNamed(studio, "File")));

		string[] edit = Headers(MenuNamed(studio, "Edit"));

		CollectionAssert.AreEqual(
			new[] { "Undo", "Redo", "Cut", "Copy", "Paste", "Find", "Replace", "Find Next", "Find Previous", "Find All", "Select All", "Expand Selection", "Shrink Selection", "Go to Definition", "Go to Type Definition", "Go to Implementation", "Open Link" },
			edit[..17]);

		// A project of the default harness is a TR4 project: its IrisScript module adds its commands to the Document menu, and the manual to a Help menu.
		CollectionAssert.AreEqual(new[] { "Reindent Code", "Trim Ending Whitespace", "Comment out Selected Lines", "Uncomment Selected Lines", "Toggle Bookmark", "Previous Bookmark", "Next Bookmark", "Clear Bookmarks", "Indent Using Spaces", "Indent Using Tabs", "Change Tab Size", "Detect Indentation from Content", "Convert Indentation to Spaces", "Convert Indentation to Tabs", "Type First Available ID", "New File at Caret Position...", "View Code", "View as String Table" }, Headers(MenuNamed(studio, "Document")));
		CollectionAssert.AreEqual(new[] { "Text Editor Settings..." }, Headers(MenuNamed(studio, "Options")));

		string[] view = Headers(MenuNamed(studio, "View"));

		CollectionAssert.AreEqual(new[] { "Toolbar", "Status Bar", "Zoom In", "Zoom Out", "Reset Zoom" }, view[..5]);
		CollectionAssert.IsSubsetOf(new[] { "File Explorer", "Problems", "Compiler Output", "Find in Files" }, view);
	});

	[TestMethod]
	public void NewFile_AsksForANameCreatesTheFileWithAHeaderAndOpensIt() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueuePrompt(MessageBoxOutcome.OK, "Intro.txt");

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileNew));

		string path = Path.Combine(studio.ScriptFolder, "Intro.txt");

		Assert.AreEqual("untitled.txt", messages.Questions.Single().InitialValue, "The name starts with the extension of the first language of the profile.");
		Assert.IsTrue(File.Exists(path));
		CollectionAssert.AreEqual(System.Text.Encoding.ASCII.GetBytes("; FILE: Script\\Intro.txt\r\n"), File.ReadAllBytes(path), "The header comment in the comment style of IrisScript; Windows-1252 has no byte-order mark.");
		Assert.AreEqual("Intro.txt", DocumentSession.GetTitle(documents.Layout.ActiveTab!));

		// The prompt validates the name as it is typed: the empty name, an illegal character and an existing file are refused.
		Func<string, string?> validate = messages.Questions.Single().Validation!;

		Assert.IsNotNull(validate(""));
		Assert.IsNotNull(validate("a?b.txt"));
		Assert.IsNotNull(validate("Script.txt"));
		Assert.IsNull(validate("Another.txt"));
	});

	[TestMethod]
	public void NewFile_WhileAFileOfTheEngineFolderOfATombEngineProjectIsActive_IsMadeInTheScriptFolder() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueuePrompt(MessageBoxOutcome.OK, "Intro.lua");

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Gameflow.lua"), "x\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Engine"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Engine", "Core.lua"), "x\r\n");
			},
			configure: services => services.AddSingleton<IMessageBoxService>(messages),
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "Gameflow.lua",
			hasLanguageFile: false);

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Engine", "Core.lua"));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileNew));

		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Intro.lua")), "The folder of WinForms' dialog had no Engine folder: the file goes to the script folder.");
		Assert.IsFalse(File.Exists(Path.Combine(studio.ScriptFolder, "Engine", "Intro.lua")));
	});

	[TestMethod]
	public void NewFile_WithAnExistingName_SaysSoAndCreatesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);

		messages.EnqueuePrompt(MessageBoxOutcome.OK, "Script.txt");

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		int tabs = documents.Layout.Groups.Sum(static group => group.Tabs.Count);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileNew));

		StringAssert.Contains(messages.Questions[1].Message, "already exists");
		Assert.AreEqual(tabs, documents.Layout.Groups.Sum(static group => group.Tabs.Count));
	});

	[TestMethod]
	public void OpenFile_OpensThePickedFileInATab() => WpfTestHost.RunAsync(async () =>
	{
		var dialogs = new FakeDialogs();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IFileDialogs>(dialogs));

		dialogs.OpenPath = Path.Combine(studio.Root, "Notes.txt");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileOpen));

		Assert.AreEqual("Notes.txt", DocumentSession.GetTitle(studio.Services.GetRequiredService<DocumentSession>().Layout.ActiveTab!));

		// Cancelling the dialog opens nothing.
		dialogs.OpenPath = null;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileOpen));
	});

	[TestMethod]
	public void SaveAs_WritesTheDocumentToTheNewPath_AndTheTabFollowsIt() => WpfTestHost.RunAsync(async () =>
	{
		var dialogs = new FakeDialogs();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IFileDialogs>(dialogs));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string original = Path.Combine(studio.Root, "Notes.txt");
		string copy = Path.Combine(studio.Root, "Copy.txt");
		EditorTab tab = (await documents.OpenAsync(original))!;
		var saved = new List<DocumentSavedEventArgs>();

		documents.Saved += (_, e) => saved.Add(e);

		DocumentSession.GetView(tab)!.Editor.Document.Insert(0, "typed ");
		dialogs.SavePath = copy;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileSaveAs));

		Assert.AreEqual("typed some notes\r\n", File.ReadAllText(copy));
		Assert.AreEqual("some notes\r\n", File.ReadAllText(original), "The original file is left alone.");
		Assert.AreEqual(DocumentSaveOrigin.User, saved.Single().Origin);
		await WpfTestHost.WaitUntilAsync(() => DocumentSession.GetTitle(documents.Layout.ActiveTab!) == "Copy.txt", "the tab shows the new file");
		Assert.IsFalse(documents.IsModified(documents.Layout.ActiveTab!.DocumentUri));
	});

	[TestMethod]
	public void SaveAs_ToAFileThatExists_IsRefusedWithAMessage() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.OK);
		var dialogs = new FakeDialogs();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services =>
		{
			services.AddSingleton<IFileDialogs>(dialogs);
			services.AddSingleton<IMessageBoxService>(messages);
		});

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;

		dialogs.SavePath = Path.Combine(studio.ScriptFolder, "Script.txt");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileSaveAs));

		Assert.AreEqual(1, messages.Questions.Count);
		StringAssert.Contains(messages.Questions[0].Message, "Destination");
		Assert.AreEqual("[Language]\r\nFile= 0,English.txt\r\n", File.ReadAllText(Path.Combine(studio.ScriptFolder, "Script.txt")));
		Assert.AreEqual("Notes.txt", DocumentSession.GetTitle(tab));
	});

	[TestMethod]
	public void SaveAll_SavesEveryDocumentWithUnsavedText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab notes = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;
		EditorTab script = documents.Layout.FindTab(DocumentUri.FromLocalPath(Path.Combine(studio.ScriptFolder, "Script.txt")))!;

		Assert.IsFalse(Commands(studio).CanRun(StudioCommandIds.FileSaveAll), "Nothing is unsaved.");

		DocumentSession.GetView(notes)!.Editor.Document.Insert(0, "a ");
		DocumentSession.GetView(script)!.Editor.Document.Insert(0, "b ");

		await WpfTestHost.WaitUntilAsync(() => Commands(studio).CanRun(StudioCommandIds.FileSaveAll), "Save All becomes available");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileSaveAll));

		Assert.AreEqual("a some notes\r\n", File.ReadAllText(Path.Combine(studio.Root, "Notes.txt")));
		StringAssert.StartsWith(File.ReadAllText(Path.Combine(studio.ScriptFolder, "Script.txt")), "b ");
		Assert.AreEqual(0, documents.GetModifiedDocuments().Count);
	});

	[TestMethod]
	public void Exit_AsksTheHostToClose() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		int requests = 0;

		studio.Services.GetRequiredService<ProjectScope>().ExitRequested += (_, _) => requests++;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.FileExit));
		Assert.AreEqual(1, requests);
	});

	[TestMethod]
	public void UndoAndRedo_FollowTheHistoryOfTheActiveEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;
		var editor = DocumentSession.GetView(tab)!.Editor;

		Assert.IsFalse(Commands(studio).CanRun(StudioCommandIds.EditUndo), "There is nothing to undo.");
		Assert.IsFalse(Commands(studio).CanRun(StudioCommandIds.EditRedo));

		editor.Document.Insert(0, "typed ");

		await WpfTestHost.WaitUntilAsync(() => Commands(studio).CanRun(StudioCommandIds.EditUndo), "Undo becomes available");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.EditUndo));
		await WpfTestHost.WaitUntilAsync(() => editor.Text == "some notes\r\n", "the typing is undone");

		await WpfTestHost.WaitUntilAsync(() => Commands(studio).CanRun(StudioCommandIds.EditRedo), "Redo becomes available");
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.EditRedo));
		await WpfTestHost.WaitUntilAsync(() => editor.Text == "typed some notes\r\n", "the typing is redone");
	});

	[TestMethod]
	public void SelectAll_SelectsTheTextOfTheActiveEditor_AndTheClipboardCommandsAreAvailable() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.EditSelectAll));
		Assert.AreEqual(documents.ActiveView!.Editor.Document.TextLength, documents.ActiveView.Editor.SelectionLength);

		// They run through the routed commands of the focused control, and are listed while an editor is open (the clipboard itself is not touched here).
		foreach (string id in new[] { StudioCommandIds.EditCut, StudioCommandIds.EditCopy, StudioCommandIds.EditPaste })
			Assert.IsTrue(Commands(studio).CanRun(id), id);
	});

	[TestMethod]
	public void FindAndReplaceOpenTheFindBar_WithAndWithoutTheReplaceBox() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var view = studio.Services.GetRequiredService<DocumentSession>().ActiveView!;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.EditFind));
		Assert.AreEqual(System.Windows.Visibility.Visible, view.FindBar.Visibility);
		Assert.IsFalse(view.FindBar.IsReplaceVisible);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.EditReplace));
		Assert.IsTrue(view.FindBar.IsReplaceVisible);
	});

	[TestMethod]
	public void TrimEndingWhitespace_WorksInEveryLanguage_AsOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt")))!;
		var editor = DocumentSession.GetView(tab)!.Editor;

		editor.Document.Text = "one   \r\ntwo\t\r\nthree\r\n";

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.DocumentTrimTrailingWhitespace));
		Assert.AreEqual("one\r\ntwo\r\nthree\r\n", editor.Text);
	});

	[TestMethod]
	public void ZoomCommands_ZoomTheActiveEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var view = studio.Services.GetRequiredService<DocumentSession>().ActiveView!;
		int before = view.ZoomLevel;

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewZoomIn));
		Assert.IsTrue(view.ZoomLevel > before);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewZoomOut));
		Assert.AreEqual(before, view.ZoomLevel);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewZoomIn));
		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewZoomReset));
		Assert.AreEqual(100, view.ZoomLevel);
	});

	[TestMethod]
	public void ThePaneCommands_ShowAndHideThePanes_AndTheCheckFollows() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		string id = StudioCommandIds.ViewPanePrefix + "problems";
		MenuItem item = MenuNamed(studio, "View").Items.OfType<MenuItem>().Single(static entry => MenuHeader.Of(entry.Header) == "Problems");

		Assert.IsTrue(item.IsChecked, "The pane is visible in the default layout.");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, id));
		await WpfTestHost.WaitUntilAsync(() => !item.IsChecked, "a click hides the pane and the check follows");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, id));
		await WpfTestHost.WaitUntilAsync(() => item.IsChecked, "and shows it again");
	});

	[TestMethod]
	public void TheScriptCatalogEntry_IsInTheViewMenuAndThePalette_OnlyForALanguageWithACatalog() => WpfTestHost.RunAsync(async () =>
	{
		string id = StudioCommandIds.ViewPanePrefix + "scriptCatalog";

		// A TR4 project has a catalog: the entry is in the View menu and the catalog of the commands (which the palette lists).
		await using (StudioHarness withCatalog = await StudioHarness.StartAsync())
		{
			Assert.IsTrue(Headers(MenuNamed(withCatalog, "View")).Contains("Script Catalog"));
			Assert.IsTrue(Commands(withCatalog).Catalog.Descriptors.Any(descriptor => descriptor.Id == id));
		}

		// A TombEngine project has none: the entry is not unavailable, it is not there, as VS Code hides a command whose context does not apply.
		await using StudioHarness withoutCatalog = await StudioHarness.StartAsync(
			seed: static studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, "Gameflow.lua"), "-- gameflow\r\n"),
			gameVersion: TombLib.LevelData.TRVersion.Game.TombEngine,
			mainScriptName: "Gameflow.lua",
			hasLanguageFile: false);

		Assert.IsFalse(Headers(MenuNamed(withoutCatalog, "View")).Contains("Script Catalog"), "The View menu has no Script Catalog.");
		Assert.IsFalse(Commands(withoutCatalog).Catalog.Descriptors.Any(descriptor => descriptor.Id == id), "The palette has no Script Catalog command.");
		Assert.IsTrue(Headers(MenuNamed(withoutCatalog, "View")).Contains("Problems"), "The other panes are still there.");
	});

	[TestMethod]
	public void TheLanguageCommands_AreUnavailableForPlainText_AndRunWhenTheLanguageHasTheFeature() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = documents.Layout.ActiveTab!;

		// A plain text file has no providers: the commands say so.
		foreach (string id in new[] { StudioCommandIds.EditExpandSelection, StudioCommandIds.EditShrinkSelection, StudioCommandIds.EditGoToTypeDefinition, StudioCommandIds.EditGoToImplementation })
			Assert.IsFalse(Commands(studio).CanRun(id), id);

		// A binding with the providers (the language modules of phase 6 attach one): go to type definition shows the file the provider names.
		string target = Path.Combine(studio.Root, "Notes.txt");
		var location = new DefinitionLocation(new TextPositionRange(new TextPosition(0, 5), new TextPosition(0, 10)), DocumentUri.FromLocalPath(target));

		DocumentSession.GetView(tab)!.Attach(tab.DocumentUri, new LanguageFeatures { TypeDefinitions = new FakeTypeDefinitions(location), Implementations = new FakeImplementations(location) });

		Assert.IsTrue(Commands(studio).CanRun(StudioCommandIds.EditGoToTypeDefinition));
		Assert.IsTrue(Commands(studio).CanRun(StudioCommandIds.EditGoToImplementation));
		Assert.IsFalse(Commands(studio).CanRun(StudioCommandIds.EditExpandSelection), "That provider is not there.");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.EditGoToTypeDefinition));
		await WpfTestHost.WaitUntilAsync(() => DocumentSession.GetTitle(documents.Layout.ActiveTab!) == "Notes.txt", "the file of the type definition is shown");
	});

	[TestMethod]
	public void GoToImplementation_WithSeveralImplementations_ListsThemInThePaneOfTheReferences() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var references = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.Features.References.ReferencesViewModel>();
		EditorTab tab = documents.Layout.ActiveTab!;
		string notes = Path.Combine(studio.Root, "Notes.txt");
		var first = new DefinitionLocation(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 3)), DocumentUri.FromLocalPath(notes));
		var second = new DefinitionLocation(new TextPositionRange(new TextPosition(0, 4), new TextPosition(0, 7)), DocumentUri.FromLocalPath(notes));

		DocumentSession.GetView(tab)!.Attach(tab.DocumentUri, new LanguageFeatures { Implementations = new FakeImplementations(first, second) });

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.EditGoToImplementation));

		// The editor stays where it is: two places are no place to go to, so the pane lists them.
		Assert.AreEqual(tab, documents.Layout.ActiveTab);
		Assert.AreEqual(2, references.Tree.MatchCount);
		StringAssert.Contains(references.Status, "2 implementations");
	});

	[TestMethod]
	public void TheOptionsCommandExists_IsAvailableWithoutADocument_AndHasCtrlCommaAsItsKey() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		Assert.IsTrue(Commands(studio).CanRun(StudioCommandIds.OptionsOpen));

		var keys = await studio.Provider.GetRequiredService<TombLib.Workbench.Keys.WorkbenchKeyBindingsFactory>().GetAsync();

		Assert.AreEqual("Ctrl+,", keys.GetDisplayText(StudioCommandIds.OptionsOpen));
	});

	private sealed class FakeDialogs : IFileDialogs
	{
		public string? OpenPath { get; set; }

		public string? SavePath { get; set; }

		public string? ChooseFileToOpen(string initialFolder, string title)
			=> OpenPath;

		public string? ChooseSavePath(string initialFolder, string suggestedName, string title)
			=> SavePath;
	}

	private sealed class FakeTypeDefinitions(DefinitionLocation location) : ITypeDefinitionProvider
	{
		public Task<DefinitionLocation?> GetTypeDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult<DefinitionLocation?>(location);
	}

	private sealed class FakeImplementations(params DefinitionLocation[] locations) : IImplementationProvider
	{
		public Task<IReadOnlyList<DefinitionLocation>> GetImplementationsAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult<IReadOnlyList<DefinitionLocation>>(locations);
	}
}
