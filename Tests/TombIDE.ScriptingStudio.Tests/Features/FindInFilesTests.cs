using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// Find in Files and Replace in Files (phase 7): the grouped results, the default excludes, the include globs, the unsaved text of an open document, the
/// confirmation and the single undo step of a replacement, and the commands that open the pane.
/// </summary>
[TestClass]
public class FindInFilesTests
{
	private static Task<StudioHarness> StartAsync(ScriptedMessageBox? messages = null)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n; needle in the script\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nneedle one\r\nNEEDLE two\r\nhay\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Inc"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Inc", "More.txt"), "a needle here\r\nnothing\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, ".tide", "state"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".tide", "state", "tabs.txt"), "needle hidden\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, ".API"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, ".API", "stub.txt"), "needle stub\r\n");
			},
			configure: services =>
			{
				if (messages is not null)
					services.AddSingleton<IMessageBoxService>(messages);
			});

	private static async Task<FindInFilesViewModel> SearchAsync(StudioHarness studio, string text, Action<FindInFilesViewModel>? configure = null)
	{
		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		// One view model serves the project, so every search starts from the defaults.
		search.MatchCase = false;
		search.MatchWholeWord = false;
		search.UseRegex = false;
		search.IncludeText = string.Empty;
		search.FindText = text;
		configure?.Invoke(search);

		await search.FindAsync();

		return search;
	}

	private static string[] Files(FindInFilesViewModel search)
		=> [.. search.Results.Roots.Select(static root => root.Label)];

	[TestMethod]
	public void TheResults_AreGroupedByFile_WithTheirCounts_AndTheDefaultExcludesLeaveOutTheStateAndTheStubs() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		FindInFilesViewModel search = await SearchAsync(studio, "needle");

		CollectionAssert.AreEqual(new[] { "English.txt", Path.Combine("Inc", "More.txt"), "Script.txt" }, Files(search), "The files in order; .tide and .API are never searched by default.");

		ResultNode english = search.Results.Roots[0];

		Assert.AreEqual("2", english.Badge, "The number of matches of the file (the search ignores case by default).");
		Assert.AreEqual(2, english.Children.Count);
		Assert.AreEqual("2: needle one", english.Children[0].Label);
		StringAssert.Contains(search.Status, "4 results in 3 files");
		Assert.IsTrue(search.HasResults);
	});

	[TestMethod]
	public void TheOptions_MatchCase_WholeWord_Regex_AndTheIncludeGlobs_NarrowTheSearch() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		FindInFilesViewModel cased = await SearchAsync(studio, "NEEDLE", static search => search.MatchCase = true);

		Assert.AreEqual(1, cased.Results.Roots.Count);
		Assert.AreEqual("English.txt", cased.Results.Roots[0].Label);
		Assert.AreEqual(1, cased.Results.Roots[0].Children.Count);

		FindInFilesViewModel word = await SearchAsync(studio, "need", static search => search.MatchWholeWord = true);

		Assert.AreEqual(0, word.Results.Roots.Count, "A part of a word is not a whole word.");
		StringAssert.Contains(word.Status, "No match");

		FindInFilesViewModel regex = await SearchAsync(studio, "ne+dle (one|two)", static search => search.UseRegex = true);

		Assert.AreEqual(1, regex.Results.Roots.Count);
		Assert.AreEqual(2, regex.Results.Roots[0].Children.Count);

		FindInFilesViewModel included = await SearchAsync(studio, "needle", static search => search.IncludeText = "Inc/**, Script.txt");

		CollectionAssert.AreEqual(new[] { Path.Combine("Inc", "More.txt"), "Script.txt" }, Files(included));

		FindInFilesViewModel broken = await SearchAsync(studio, "(unclosed", static search => search.UseRegex = true);

		StringAssert.Contains(broken.Status, "not valid");
		Assert.AreEqual(0, broken.Results.Roots.Count);
	});

	[TestMethod]
	public void AnOpenDocumentWithUnsavedText_IsSearchedAsTheEditorHoldsIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string more = Path.Combine(studio.ScriptFolder, "Inc", "More.txt");
		var tab = await documents.OpenAsync(more);

		DocumentSession.ViewOf(tab)!.Editor.Document.Insert(0, "; unsaved zzz\r\n");

		FindInFilesViewModel search = await SearchAsync(studio, "zzz");

		CollectionAssert.AreEqual(new[] { Path.Combine("Inc", "More.txt") }, Files(search), "The typed text is not on disk, and is found.");
	});

	[TestMethod]
	public void AMatchThatIsActivated_GoesToItsPlace() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		FindInFilesViewModel search = await SearchAsync(studio, "needle");
		ResultNode match = search.Results.Roots[1].Children[0];

		await search.NavigateAsync(match);

		var view = studio.Services.GetRequiredService<DocumentSession>().ActiveView!;

		Assert.AreEqual("More.txt", Path.GetFileName(view.DocumentUri!.LocalPath));
		Assert.AreEqual(0, view.Editor.Document.GetLineByOffset(view.Editor.CaretOffset).LineNumber - 1, "The first line of the file.");
		Assert.AreEqual(2, view.Editor.CaretOffset, "At the start of the match (after 'a ').");
	});

	[TestMethod]
	public void ReplaceAll_AsksWithTheCounts_NoLeavesEveryFile_YesIsOneUndoStep() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No, MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StartAsync(messages);

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string english = Path.Combine(studio.ScriptFolder, "English.txt");
		string more = Path.Combine(studio.ScriptFolder, "Inc", "More.txt");
		var tab = await documents.OpenAsync(more);

		FindInFilesViewModel search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		search.FindText = "needle";
		search.ReplaceText = "pin";
		search.ShowReplace = true;

		await search.ReplaceAllAsync();

		StringAssert.Contains(messages.Questions[0].Message, "4 matches in 3 files");
		StringAssert.Contains(messages.Questions[0].Message, "'needle' becomes 'pin'");
		Assert.AreEqual(MessageBoxDefaultButton.Button2, messages.Questions[0].DefaultButton, "The safe answer is the default.");
		Assert.IsTrue(File.ReadAllText(english).Contains("needle", StringComparison.Ordinal), "No leaves every file as it was.");

		await search.ReplaceAllAsync();

		Assert.IsTrue(File.ReadAllText(english).Contains("pin one", StringComparison.Ordinal), "The file that no tab shows is written.");
		Assert.IsTrue(File.ReadAllText(more).Contains("needle", StringComparison.Ordinal), "The open document is changed in its editor and stays unsaved.");
		Assert.IsTrue(DocumentSession.ViewOf(tab)!.Editor.Text.Contains("a pin here", StringComparison.Ordinal));
		Assert.IsTrue(documents.IsModified(tab.DocumentUri));
		StringAssert.Contains(search.Status, "Replaced 4 matches in 3 files");

		// The call has settled the views: the step of the open document is there at once.
		Assert.IsTrue(documents.Undo.GetHistory(tab.DocumentUri) is { CanUndo: true }, "The undo entry of the open document exists when the replacement is done.");

		// One undo takes the whole replacement back, in every document.
		_ = await documents.Undo.UndoAsync(documents.Undo.GetHistory(tab.DocumentUri));

		Assert.IsTrue(DocumentSession.ViewOf(tab)!.Editor.Text.Contains("a needle here", StringComparison.Ordinal), "The open document is back.");
		Assert.IsTrue(File.ReadAllText(english).Contains("needle one", StringComparison.Ordinal), "The written file is back too.");
	});

	[TestMethod]
	public void TheCommands_OpenThePane_SeedTheFindBoxWithTheSelection_AndAskForTheFocus() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();
		bool focused = false;

		search.FocusRequested += (_, _) => focused = true;

		var view = documents.ActiveView!;

		view.Editor.Select(view.Editor.Text.IndexOf("Language", StringComparison.Ordinal), 8);

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.SearchFindInFiles))).Outcome);

		Assert.AreEqual("Language", search.FindText);
		Assert.IsFalse(search.ShowReplace);
		Assert.IsTrue(focused);

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.SearchReplaceInFiles))).Outcome);
		Assert.IsTrue(search.ShowReplace);
	});

	[TestMethod]
	public void NothingToFind_SaysSo_AndSearchesNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		FindInFilesViewModel search = await SearchAsync(studio, string.Empty);

		Assert.AreEqual(0, search.Results.Roots.Count);
		StringAssert.Contains(search.Status, "nothing to find");
	});

	[TestMethod]
	public void TheSummary_SaysResultsAndFiles_WithTheSingularForms_AndFollowsADismissedResult() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		FindInFilesViewModel one = await SearchAsync(studio, "a needle here");

		Assert.AreEqual("1 result in 1 file", one.Status);

		FindInFilesViewModel twoInOne = await SearchAsync(studio, "needle", static search => search.IncludeText = "English.txt");

		Assert.AreEqual("2 results in 1 file", twoInOne.Status);

		FindInFilesViewModel many = await SearchAsync(studio, "needle");

		Assert.AreEqual("4 results in 3 files", many.Status);

		// Delete removes a result from the list, and the summary counts what is left.
		many.Results.Select(many.Results.Rows[1]);
		many.Results.DismissCommand.Execute(null);

		Assert.AreEqual("3 results in 3 files", many.Status);
	});

	[TestMethod]
	public void TheToolbarCommands_ClearTheResults_CollapseAndExpandThem_AndRefreshRunsTheSearchAgain() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		FindInFilesViewModel search = await SearchAsync(studio, "needle");

		Assert.AreEqual(7, search.Results.Rows.Count, "Three files and their four matches.");

		search.Results.CollapseAllCommand.Execute(null);

		Assert.AreEqual(3, search.Results.Rows.Count);

		search.Results.ExpandAllCommand.Execute(null);

		Assert.AreEqual(7, search.Results.Rows.Count);

		search.Results.CollapseAllCommand.Execute(null);
		await search.FindCommand.ExecuteAsync(null);

		Assert.AreEqual(3, search.Results.Rows.Count, "A refresh keeps the files that the user closed.");

		search.ClearResultsCommand.Execute(null);

		Assert.AreEqual(0, search.Results.Rows.Count);
		Assert.IsTrue(search.IsEmpty, "The pane is as it was before the first search.");
		Assert.IsFalse(search.Results.CollapseAllCommand.CanExecute(null));
	});

	[TestMethod]
	public void F4AndShiftF4_WalkTheResults_AreUnavailableWithNone_AndLeaveTheKeyToTheHostThen() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsFalse(commands.CanRun(StudioCommandIds.SearchNextResult), "With no result the key is not taken: F4 reaches the host and launches the game.");
		Assert.IsFalse(commands.CanRun(StudioCommandIds.SearchPreviousResult));

		FindInFilesViewModel search = await SearchAsync(studio, "needle");

		Assert.IsTrue(commands.CanRun(StudioCommandIds.SearchNextResult));

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.SearchNextResult))).Outcome);
		Assert.AreEqual(2, ((ResultMatchRow)search.Results.SelectedRow!).Text.Line, "The first match of the first file (English.txt, line 2) is selected.");

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.SearchPreviousResult))).Outcome);
		Assert.AreEqual(3, ((ResultMatchRow)search.Results.SelectedRow!).Text.Line, "Previous from the first match wraps to the last (Script.txt line 3).");

		search.ClearResultsCommand.Execute(null);

		Assert.IsFalse(commands.CanRun(StudioCommandIds.SearchNextResult), "A cleared list gives the key back to the host.");
	});
}
