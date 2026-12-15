using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The scopes of the find widget that reach past one document (owner feedback 3): the block of the language around the caret, the steps that go on to the next and the previous
/// document with a match, Find All into the pane, Replace All over several documents, and what the widget keeps for the user.
/// </summary>
[TestClass]
public class FindScopeTests
{
	private const string ScriptText = "[Language]\r\nFile= 0,English.txt\r\n; needle in the script\r\n\r\n[Options]\r\nFlags= 1\r\n; needle again\r\n";

	private static Task<StudioHarness> StartAsync(ScriptedMessageBox? messages = null)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), ScriptText);
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nneedle one\r\nNEEDLE two\r\nhay\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Inc"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Inc", "More.txt"), "a needle here\r\nnothing\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Inc", "Empty.txt"), "nothing to find\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, ".tide", "state"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".tide", "state", "tabs.txt"), "needle hidden\r\n");
			},
			configure: services =>
			{
				if (messages is not null)
					services.AddSingleton<IMessageBoxService>(messages);
			});

	private static string Path_(StudioHarness studio, params string[] parts)
		=> Path.Combine([studio.ScriptFolder, .. parts]);

	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string path)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		EditorTab tab = (await documents.OpenAsync(path, editorId: TextStudioEditor.Id))!;

		return DocumentSession.GetView(tab)!;
	}

	private static void AssertSequence(string[] expected, IEnumerable<string> actual)
		=> CollectionAssert.AreEqual(expected, actual.ToArray(), "actual: " + string.Join("|", actual));

	private static void AssertShows(StudioHarness studio, DocumentSession documents, params string[] parts)
		=> Assert.IsTrue(string.Equals(Path_(studio, parts), documents.ActiveView?.DocumentUri?.LocalPath, StringComparison.OrdinalIgnoreCase), $"The active document is {documents.ActiveView?.DocumentUri?.LocalPath}.");

	private static FindBarState State(string text, FindScopeKind scope, string replacement = "", bool preserveCase = false)
		=> new(new FindQuery(text), replacement, preserveCase, scope, ShowReplace: replacement.Length > 0);

	[TestMethod]
	public void TheBlockOfAClassicScriptSection_IsNamedByTheSectionAroundTheCaret() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ScriptEditorView view = await OpenAsync(studio, Path_(studio, "Script.txt"));

		await WpfTestHost.WaitUntilAsync(() => view.GetBlockAt(ScriptText.IndexOf("needle in", StringComparison.Ordinal)) is not null, "the sections of the script");

		FindBlock? first = view.GetBlockAt(ScriptText.IndexOf("needle in", StringComparison.Ordinal));
		FindBlock? second = view.GetBlockAt(ScriptText.IndexOf("needle again", StringComparison.Ordinal));

		Assert.IsNotNull(first);
		Assert.IsNotNull(second);
		StringAssert.Contains(first.Value.Name, "Language");
		StringAssert.Contains(second.Value.Name, "Options");
		Assert.IsTrue(first.Value.Range.EndOffset <= second.Value.Range.Offset + 1, "The two sections are apart.");
		StringAssert.Contains(view.Editor.Document.GetText(first.Value.Range.Offset, first.Value.Range.Length), "needle in the script");
		Assert.IsFalse(view.Editor.Document.GetText(first.Value.Range.Offset, first.Value.Range.Length).Contains("needle again", StringComparison.Ordinal));
	});

	[TestMethod]
	public void TheScopeList_OffersTheBlockByNameAndTheScopesPastTheDocument_AndHidesTheBlockOutsideOne() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ScriptEditorView view = await OpenAsync(studio, Path_(studio, "Script.txt"));

		await WpfTestHost.WaitUntilAsync(() => view.GetBlockAt(ScriptText.IndexOf("needle in", StringComparison.Ordinal)) is not null, "the sections of the script");

		view.Editor.CaretOffset = ScriptText.IndexOf("needle again", StringComparison.Ordinal);
		view.FindBar.Open(showReplace: false);

		string[] labels = [.. view.FindBar.ScopeItems.Select(static item => item.Label)];

		StringAssert.StartsWith(labels[0], "Current block (");
		StringAssert.Contains(labels[0], "Options");
		AssertSequence(["Current document", "All open documents", "Current project"], labels[1..]);

		// A caret in no block has no entry for it.
		view.Editor.Document.Insert(0, "\r\nfree text\r\n\r\n");
		view.Editor.CaretOffset = 2;

		await WpfTestHost.WaitUntilAsync(() => view.FindBar.ScopeItems.All(static item => item.Kind != FindScopeKind.CurrentBlock) || view.GetBlockAt(2) is not null, "the list follows the caret");
	});

	[TestMethod]
	public void FindNext_PastTheLastMatchOfTheOpenDocuments_GoesOnToTheNextDocumentWithAMatch_AndFindPreviousBack() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView script = await OpenAsync(studio, Path_(studio, "Script.txt"));
		ScriptEditorView english = await OpenAsync(studio, Path_(studio, "English.txt")); Assert.IsNotNull(english, "english");
		ScriptEditorView empty = await OpenAsync(studio, Path_(studio, "Inc", "Empty.txt")); Assert.IsNotNull(empty, "empty");
		ScriptEditorView more = await OpenAsync(studio, Path_(studio, "Inc", "More.txt")); Assert.IsNotNull(more, "more");

		// The tabs are in the order they were opened; the script is the first one that this test opens next to the main script.
		ScriptEditorView[] views = [.. documents.Views];

		Assert.IsTrue(views.Contains(script) && views.Contains(english) && views.Contains(empty) && views.Contains(more), "views: " + string.Join(", ", views.Select(static v => v.DocumentUri?.LocalPath)) + " | script=" + script.DocumentUri + " english=" + english.DocumentUri + " empty=" + empty.DocumentUri + " more=" + more.DocumentUri);

		script.FindBar.Open(showReplace: false);
		script.FindBar.Query = new FindQuery("needle");
		script.FindBar.Scope = FindScopeKind.OpenDocuments;

		string scriptText = script.Editor.Document.Text;

		script.Editor.Select(scriptText.LastIndexOf("needle", StringComparison.Ordinal), 6);

		// The documents in the order of their tabs; the one after the script that has a match is the one to go to.
		int scriptIndex = Array.IndexOf(views, script);
		ScriptEditorView expected = views.Skip(scriptIndex + 1).Concat(views.Take(scriptIndex)).First(static view => view.Editor.Text.Contains("needle", StringComparison.OrdinalIgnoreCase));

		Assert.IsTrue(await script.FindBar.FindNextAsync(), "step; expected " + expected.DocumentUri + " active " + documents.ActiveView?.DocumentUri);

		Assert.AreSame(expected, documents.ActiveView, "The next document with a match is shown.");
		Assert.IsTrue(expected.FindBar.IsOpen, "Its bar took over.");
		Assert.IsFalse(script.FindBar.IsOpen, "The bar of the document that was left is closed.");
		Assert.AreEqual(FindScopeKind.OpenDocuments, expected.FindBar.Scope);
		Assert.AreEqual("needle", expected.FindBar.Query.Text);
		Assert.AreEqual("needle", expected.Editor.SelectedText.ToLowerInvariant());
		Assert.AreEqual(expected.Editor.Text.IndexOf("needle", StringComparison.OrdinalIgnoreCase), expected.Editor.SelectionStart, "The first match of the document is selected.");
		Assert.AreNotSame(empty, expected, "A document without a match is passed over.");

		// Going back from the first match of that document returns to the script and its last match.
		Assert.IsTrue(await expected.FindBar.FindPreviousAsync());

		Assert.AreSame(script, documents.ActiveView);
		Assert.AreEqual(scriptText.LastIndexOf("needle", StringComparison.Ordinal), script.Editor.SelectionStart, "The last match of the previous document is selected.");
		Assert.IsNotNull(english);
		Assert.IsNotNull(more);
	});

	[TestMethod]
	public void FindNext_InTheProjectScope_OpensTheNextFileWithAMatch_InThePathOrder_AndLeavesOutTheStateFolder() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView script = await OpenAsync(studio, Path_(studio, "Script.txt"));
		string scriptText = script.Editor.Document.Text;

		script.FindBar.Open(showReplace: false);
		script.FindBar.Query = new FindQuery("needle");
		script.FindBar.Scope = FindScopeKind.Project;
		script.Editor.Select(scriptText.LastIndexOf("needle", StringComparison.Ordinal), 6);

		// After the last file in path order (Script.txt) comes the first one: English.txt, which no tab shows yet.
		Assert.IsFalse(documents.Views.Any(view => string.Equals(view.DocumentUri?.LocalPath, Path_(studio, "English.txt"), StringComparison.OrdinalIgnoreCase)));
		Assert.IsTrue(await script.FindBar.FindNextAsync());

		AssertShows(studio, documents, "English.txt");
		Assert.AreEqual(FindScopeKind.Project, documents.ActiveView.FindBar.Scope);
		Assert.AreEqual("needle", documents.ActiveView.Editor.SelectedText.ToLowerInvariant());

		// And on: Inc\More.txt follows English.txt, and the state folder is never visited.
		documents.ActiveView.Editor.Select(documents.ActiveView.Editor.Text.LastIndexOf("NEEDLE", StringComparison.Ordinal), 6);

		Assert.IsTrue(await documents.ActiveView.FindBar.FindNextAsync());
		AssertShows(studio, documents, "Inc", "More.txt");

		Assert.IsTrue(await documents.ActiveView.FindBar.FindNextAsync());
		AssertShows(studio, documents, "Script.txt");
	});

	[TestMethod]
	public void FindAll_ListsTheMatchesOfEveryScopeInThePane_AndAsksThePaneToFocusTheResults() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();
		ScriptEditorView script = await OpenAsync(studio, Path_(studio, "Script.txt"));
		int focused = 0;

		search.ResultsFocusRequested += (_, _) => focused++;

		await WpfTestHost.WaitUntilAsync(() => script.GetBlockAt(ScriptText.IndexOf("needle in", StringComparison.Ordinal)) is not null, "the sections of the script");

		script.FindBar.Open(showReplace: false);
		script.FindBar.Query = new FindQuery("needle");

		// The document.
		await script.FindBar.FindAllAsync();

		Assert.AreEqual(2, search.Results.MatchCount);
		Assert.AreEqual(1, search.Results.GroupCount);
		Assert.AreEqual("needle", search.FindText, "The pane shows what was searched for.");
		Assert.AreEqual(1, focused);

		// The block around the caret.
		script.Editor.CaretOffset = ScriptText.IndexOf("needle again", StringComparison.Ordinal);
		script.FindBar.Scope = FindScopeKind.CurrentBlock;

		await script.FindBar.FindAllAsync();

		Assert.AreEqual(1, search.Results.MatchCount, "Only the section of the caret is listed.");

		// The open documents, then the project (which has the files that no tab shows, and not the state folder).
		_ = await OpenAsync(studio, Path_(studio, "Inc", "More.txt"));

		script.FindBar.Scope = FindScopeKind.OpenDocuments;

		await script.FindBar.FindAllAsync();

		Assert.AreEqual(3, search.Results.MatchCount);
		Assert.AreEqual(2, search.Results.GroupCount);

		script.FindBar.Scope = FindScopeKind.Project;

		await script.FindBar.FindAllAsync();

		Assert.AreEqual(5, search.Results.MatchCount);
		Assert.AreEqual(3, search.Results.GroupCount);
		Assert.IsFalse(search.Results.Roots.Any(static root => root.Tooltip?.Contains(".tide", StringComparison.Ordinal) == true), "The state folder is left out, as the pane leaves it out.");
		Assert.AreEqual(4, focused);
	});

	[TestMethod]
	public void FindAll_InTheOpenDocuments_MarksTheListTruncatedOnlyWhenOneDocumentReachesTheLimit() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();
		string half = string.Concat(Enumerable.Repeat("x\r\n", 15_000));

		await File.WriteAllTextAsync(Path_(studio, "First.txt"), half);
		await File.WriteAllTextAsync(Path_(studio, "Second.txt"), half);
		await File.WriteAllTextAsync(Path_(studio, "Full.txt"), string.Concat(Enumerable.Repeat("x\r\n", 20_000)));

		ScriptEditorView first = await OpenAsync(studio, Path_(studio, "First.txt"));

		_ = await OpenAsync(studio, Path_(studio, "Second.txt"));

		first.FindBar.Open(showReplace: false);
		first.FindBar.Query = new FindQuery("x");
		first.FindBar.Scope = FindScopeKind.OpenDocuments;

		await first.FindBar.FindAllAsync();

		Assert.IsTrue(search.Results.MatchCount >= 30_000, "Two documents together hold more than the limit of one list (the open script adds its own).");
		Assert.IsFalse(search.Status.Contains("limit", StringComparison.Ordinal), "The scope did not cut its list, so it is complete: " + search.Status);

		_ = await OpenAsync(studio, Path_(studio, "Full.txt"));

		await first.FindBar.FindAllAsync();

		StringAssert.Contains(search.Status, "limit", "A document whose list reaches the limit may have been cut.");
	});

	[TestMethod]
	public void FindAll_InTheOpenDocuments_SaysHowManyFilesTookTooLongToSearch() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		// A pattern that backtracks without end on a line of letters that ends in another one: the match attempt runs into its time limit.
		await File.WriteAllTextAsync(Path_(studio, "Slow.txt"), new string('a', 60) + "X");

		ScriptEditorView script = await OpenAsync(studio, Path_(studio, "Script.txt"));

		_ = await OpenAsync(studio, Path_(studio, "Slow.txt"));

		script.FindBar.Open(showReplace: false);
		script.FindBar.Query = new FindQuery("needle|(a+)+$", UseRegex: true);
		script.FindBar.Scope = FindScopeKind.OpenDocuments;

		await script.FindBar.FindAllAsync();

		Assert.IsTrue(search.Results.MatchCount >= 2, "The files that were searched are listed.");
		StringAssert.Contains(search.Status, "took too long");
	});

	[TestMethod]
	public void ReplaceAll_InTheOpenDocuments_AsksWithTheCounts_EditsTheBuffers_AndIsUndoable() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No, MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StartAsync(messages);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView script = await OpenAsync(studio, Path_(studio, "Script.txt"));
		ScriptEditorView more = await OpenAsync(studio, Path_(studio, "Inc", "More.txt")); Assert.IsNotNull(more, "more");
		string english = Path_(studio, "English.txt");

		script.FindBar.Open(showReplace: true);
		script.FindBar.Query = new FindQuery("needle");
		script.FindBar.ReplaceText = "pin";
		script.FindBar.Scope = FindScopeKind.OpenDocuments;

		Assert.AreEqual(0, await script.FindBar.ReplaceAllAsync(), "No leaves everything as it was.");
		StringAssert.Contains(messages.Questions[0].Message, "3 results in 2 files");
		StringAssert.Contains(script.Editor.Text, "needle");

		Assert.AreEqual(3, await script.FindBar.ReplaceAllAsync());

		StringAssert.Contains(script.Editor.Text, "; pin in the script");
		StringAssert.Contains(script.Editor.Text, "; pin again");
		StringAssert.Contains(more.Editor.Text, "a pin here");
		Assert.IsTrue(File.ReadAllText(english).Contains("needle one", StringComparison.Ordinal), "A file that no tab shows is not part of the open documents.");
		Assert.IsTrue(documents.IsModified(more.DocumentUri!), "The buffer stays unsaved for the user to look at.");

		// The edit went through the buffers, so one undo takes it back.
		_ = await documents.Undo.UndoAsync(documents.Undo.GetOrCreateHistory(more.DocumentUri!));

		StringAssert.Contains(more.Editor.Text, "a needle here");
	});

	[TestMethod]
	public void ReplaceAll_InTheProject_EditsTheOpenDocumentsThroughTheirBuffers_AndWritesTheClosedFiles_WithTheCaseOfTheMatches() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StartAsync(messages);

		ScriptEditorView more = await OpenAsync(studio, Path_(studio, "Inc", "More.txt")); Assert.IsNotNull(more, "more");
		string english = Path_(studio, "English.txt");

		more.FindBar.Open(showReplace: true);
		more.FindBar.Query = new FindQuery("needle");
		more.FindBar.ReplaceText = "pin";
		more.FindBar.PreserveCase = true;
		more.FindBar.Scope = FindScopeKind.Project;

		Assert.AreEqual(5, await more.FindBar.ReplaceAllAsync());

		StringAssert.Contains(messages.Questions[0].Message, "5 results in 3 files");
		StringAssert.Contains(File.ReadAllText(english), "pin one");
		StringAssert.Contains(File.ReadAllText(english), "PIN two");
		Assert.IsTrue(File.ReadAllText(Path_(studio, ".tide", "state", "tabs.txt")).Contains("needle hidden", StringComparison.Ordinal), "The state folder is not part of the project.");
		StringAssert.Contains(more.Editor.Text, "a pin here");
	});

	[TestMethod]
	public void TheTextsAndTheWidth_AreKeptInTheUserSettings_AndComeBackInANewSession() => WpfTestHost.RunAsync(async () =>
	{
		string root;

		await using (StudioHarness studio = await StartAsync())
		{
			ScriptEditorView script = await OpenAsync(studio, Path_(studio, "Script.txt"));

			script.FindBar.Open(showReplace: true);
			script.FindBar.Query = new FindQuery("alpha");
			script.FindBar.FindNext();
			script.FindBar.Query = new FindQuery("beta");
			script.FindBar.FindNext();
			script.FindBar.ReplaceText = "gamma";
			script.FindBar.ReplaceCurrent();

			script.FindBar.RequestedWidth = 640.0;

			// The grip raises this when the user lets go; the widget keeps the width and the others take it.
			var grip = (System.Windows.Controls.Primitives.Thumb)script.FindBar.Template.FindName("PART_ResizeGrip", script.FindBar);

			grip.RaiseEvent(new System.Windows.Controls.Primitives.DragCompletedEventArgs(0.0, 0.0, canceled: false) { RoutedEvent = System.Windows.Controls.Primitives.Thumb.DragCompletedEvent });

			var settings = studio.Services.GetRequiredService<ISettings>();

			await WpfTestHost.WaitUntilAsync(
				() => settings.Get(FindWidgetSettings.Width) == 640.0 && settings.Get(FindWidgetSettings.ReplaceHistory).Length == 1 && settings.Get(FindWidgetSettings.SearchHistory).Length == 2,
				$"the settings are written (width {settings.Get(FindWidgetSettings.Width)}, search [{string.Join("|", settings.Get(FindWidgetSettings.SearchHistory))}], replace [{string.Join("|", settings.Get(FindWidgetSettings.ReplaceHistory))}], the bar holds [{string.Join("|", script.FindBar.FindHistory.Items)}])",
				timeoutMilliseconds: 30000);

			AssertSequence(["beta", "alpha"], settings.Get(FindWidgetSettings.SearchHistory));
			AssertSequence(["gamma"], settings.Get(FindWidgetSettings.ReplaceHistory));

			root = await studio.StopAsync();
		}

		await using StudioHarness second = await StudioHarness.StartAsync(existingRoot: root);

		var view = second.Services.GetRequiredService<DocumentSession>().ActiveView!;

		AssertSequence(["beta", "alpha"], view.FindBar.FindHistory.Items);
		AssertSequence(["gamma"], view.FindBar.ReplaceHistory.Items);
		Assert.AreEqual(640.0, view.FindBar.RequestedWidth);
	});

	[TestMethod]
	public void TheSettingsOfTheWidget_AreRegistered_ButTheOptionsWindowDoesNotShowThem() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var registry = studio.Provider.GetRequiredService<ISettingsRegistry>();
		var keys = await studio.Provider.GetRequiredService<TombLib.Workbench.Keys.WorkbenchKeyBindingsFactory>().GetAsync();
		var model = studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);

		foreach (SettingDescriptor setting in FindWidgetSettings.All)
			Assert.IsTrue(registry.Descriptors.Contains(setting), setting.Id);

		Assert.IsFalse(model.Pages.Any(static page => page.Id == FindWidgetSettings.PageId), "The page of the find widget is not shown.");
		Assert.IsTrue(model.Pages.Any(static page => page.Id == "Editor"));
	});

	[TestMethod]
	public void FindAll_IsACommandOfTheCatalog_WithAltEnter_AndAnAccessKeyOfItsOwn() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var keys = await studio.Provider.GetRequiredService<TombLib.Workbench.Keys.WorkbenchKeyBindingsFactory>().GetAsync();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView script = await OpenAsync(studio, Path_(studio, "Script.txt"));
		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		Assert.AreEqual("Alt+Enter", keys.GetDisplayText(StudioCommandIds.EditFindAll));

		script.Editor.CaretOffset = ScriptText.IndexOf("needle", StringComparison.Ordinal) + 2;
		script.FindBar.SeedFromWordAtCaret = true;

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditFindAll))).Outcome);
		Assert.AreEqual("needle", search.FindText, "The widget opened seeded with the word at the caret and listed it.");
		Assert.AreEqual(2, search.Results.MatchCount);
	});

	[TestMethod]
	public void PickNeighbor_IsCyclic_NeverTheCurrentFile_AndStartsAtTheEndsForAFileWithoutAMatch()
	{
		string[] ordered = ["a.txt", "b.txt", "c.txt"];

		Assert.AreEqual("c.txt", FindScopeService.PickNeighbor(ordered, "b.txt", forward: true));
		Assert.AreEqual("a.txt", FindScopeService.PickNeighbor(ordered, "c.txt", forward: true));
		Assert.AreEqual("a.txt", FindScopeService.PickNeighbor(ordered, "b.txt", forward: false));
		Assert.AreEqual("c.txt", FindScopeService.PickNeighbor(ordered, "a.txt", forward: false));
		Assert.AreEqual("a.txt", FindScopeService.PickNeighbor(ordered, "z.txt", forward: true));
		Assert.AreEqual("c.txt", FindScopeService.PickNeighbor(ordered, "z.txt", forward: false));
		Assert.IsNull(FindScopeService.PickNeighbor(["a.txt"], "A.TXT", forward: true), "The only file with a match is the current one.");
		Assert.IsNull(FindScopeService.PickNeighbor([], "a.txt", forward: true));
	}
}
