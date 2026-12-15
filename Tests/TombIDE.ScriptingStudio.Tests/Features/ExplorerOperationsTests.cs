using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.FileOperations;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.Undo;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Building;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The file operations of the File Explorer (plan T29, T33, T46, phase 7): the recycle bin and the volume without one, the required files, the bookmarks of a
/// renamed file, the undo, the conflicts, the problem badges, the toolbar commands and the persisted choices.
/// </summary>
[TestClass]
public class ExplorerOperationsTests
{
	private static Task<StudioHarness> StartAsync(ScriptedMessageBox? messages = null, RecordingBin? bin = null, string? existingRoot = null)
		=> StudioHarness.StartAsync(
			seed: static studio =>
			{
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Extra.txt"), "one\r\ntwo\r\nthree\r\n");
				_ = Directory.CreateDirectory(Path.Combine(studio.ScriptFolder, "Inc"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Inc", "More.txt"), "more\r\n");
			},
			configure: services =>
			{
				if (messages is not null)
					services.AddSingleton<IMessageBoxService>(messages);

				if (bin is not null)
					services.AddSingleton<IRecycleBin>(bin);
			},
			existingRoot: existingRoot);

	private static string[] Labels(ExplorerViewModel explorer)
		=> [.. explorer.Controller.GetRows(0, explorer.Controller.RowCount).Select(static row => row.Descriptor.Label)];

	private static async Task<ExplorerViewModel> ReadyAsync(StudioHarness studio)
	{
		var explorer = studio.Services.GetRequiredService<ExplorerViewModel>();

		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("Extra.txt"), "the tree is read");

		return explorer;
	}

	[TestMethod]
	public void ADelete_AfterYes_GoesToTheRecycleBin_AndClosesTheTab() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);
		var bin = new RecordingBin();

		await using StudioHarness studio = await StartAsync(messages, bin);

		ExplorerViewModel explorer = await ReadyAsync(studio);
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string extra = Path.Combine(studio.ScriptFolder, "Extra.txt");

		_ = await documents.OpenAsync(extra);

		Assert.IsTrue(await explorer.Operations.DeleteAsync([extra]));

		CollectionAssert.AreEqual(new[] { extra }, bin.Moved);
		Assert.IsFalse(File.Exists(extra));
		Assert.IsFalse(documents.Layout.Groups.SelectMany(static group => group.Tabs).Any(tab => tab.DocumentUri.LocalPath == extra), "The tab of a deleted file closes.");
		StringAssert.Contains(messages.Questions.Single().Message, "recycle bin");
		Assert.AreEqual(MessageBoxDefaultButton.Button1, messages.Questions.Single().DefaultButton);
	});

	[TestMethod]
	public void ADelete_OnAVolumeWithoutABin_AsksAboutAPermanentDeleteFirst_AndNoLeavesTheFiles() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);
		var bin = new RecordingBin { Available = false };

		await using StudioHarness studio = await StartAsync(messages, bin);

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string extra = Path.Combine(studio.ScriptFolder, "Extra.txt");

		Assert.IsFalse(await explorer.Operations.DeleteAsync([extra]));

		Assert.IsTrue(File.Exists(extra));
		Assert.AreEqual(0, bin.Moved.Count, "A refused question never reaches the bin.");
		StringAssert.Contains(messages.Questions.Single().Message, "permanently");
		Assert.AreEqual(MessageBoxDefaultButton.Button2, messages.Questions.Single().DefaultButton, "The safe answer is the default.");
	});

	[TestMethod]
	public void ADeleteOfARequiredFile_NamesIt_DefaultsToNo_AndNoKeepsTheFile() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);
		var bin = new RecordingBin();

		await using StudioHarness studio = await StartAsync(messages, bin);

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		Assert.IsFalse(await explorer.Operations.DeleteAsync([script]));

		Assert.IsTrue(File.Exists(script));
		StringAssert.Contains(messages.Questions.Single().Message, "Script.txt");
		StringAssert.Contains(messages.Questions.Single().Message, "engine needs");
		Assert.AreEqual(MessageBoxDefaultButton.Button2, messages.Questions.Single().DefaultButton);
	});

	[TestMethod]
	public void RequiredFiles_AreFoundAtAndBelowAPath_AndANamedFolderThatHoldsOneAsksToo() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ExplorerViewModel explorer = await ReadyAsync(studio);
		ExplorerFileOperations operations = explorer.Operations;

		CollectionAssert.AreEquivalent(new[] { "Script.txt" }, operations.FindRequiredFiles([Path.Combine(studio.ScriptFolder, "Script.txt")]).ToArray());
		CollectionAssert.AreEquivalent(new[] { "Script.txt", "English.txt" }, operations.FindRequiredFiles([studio.ScriptFolder]).ToArray(), "The folder that holds them.");
		Assert.AreEqual(0, operations.FindRequiredFiles([Path.Combine(studio.ScriptFolder, "Extra.txt"), Path.Combine(studio.ScriptFolder, "Inc")]).Count);

		// The tree asks a file at a time, for every row, each time the filter changes: one lookup, the same answer as the list above.
		Assert.IsTrue(operations.IsRequiredFile(Path.Combine(studio.ScriptFolder, "Script.txt")));
		Assert.IsTrue(operations.IsRequiredFile(Path.Combine(studio.ScriptFolder, "ENGLISH.txt")), "The comparison ignores the case, as the file system does.");
		Assert.IsFalse(operations.IsRequiredFile(Path.Combine(studio.ScriptFolder, "Extra.txt")));
		Assert.IsFalse(operations.IsRequiredFile(studio.ScriptFolder), "A folder is not a required file.");
	});

	[TestMethod]
	public void ARenameOfARequiredFile_AsksFirst_AndTheAnswerDecides() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No, MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StartAsync(messages);

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		Assert.IsFalse(await explorer.Operations.ConfirmRenameAsync(script, CancellationToken.None));
		Assert.IsTrue(await explorer.Operations.ConfirmRenameAsync(script, CancellationToken.None));
		Assert.IsTrue(await explorer.Operations.ConfirmRenameAsync(Path.Combine(studio.ScriptFolder, "Extra.txt"), CancellationToken.None), "A file the engine does not need asks nothing.");
		Assert.AreEqual(2, messages.Questions.Count);
	});

	[TestMethod]
	public void ARenameAndADeleteThatLeaveBookmarksBehind_AreLoggedAsWarnings() => WpfTestHost.RunAsync(async () =>
	{
		var capture = new CapturingLoggerProvider();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static harness => File.WriteAllText(Path.Combine(harness.ScriptFolder, "Extra.txt"), "one" + (char)13 + (char)10 + "two" + (char)13 + (char)10),
			configure: services =>
			{
				services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(capture));
				services.AddScoped<IBookmarkStore>(static _ => new RefusingBookmarkStore());
			});

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string extra = Path.Combine(studio.ScriptFolder, "Extra.txt");

		FileOperationResult renamed = await explorer.Operations.Service.RenameAsync(extra, "Renamed.txt", CancellationToken.None);

		Assert.AreEqual(FileOperationOutcome.Completed, renamed.Outcome, renamed.Message);
		await WpfTestHost.WaitUntilAsync(() => capture.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("did not follow", StringComparison.Ordinal)), "the bookmarks that stayed behind are reported");

		FileOperationResult deleted = await explorer.Operations.Service.DeleteAsync([Path.Combine(studio.ScriptFolder, "Renamed.txt")], CancellationToken.None);

		Assert.AreEqual(FileOperationOutcome.Completed, deleted.Outcome, deleted.Message);
		await WpfTestHost.WaitUntilAsync(() => capture.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("could not be cleared", StringComparison.Ordinal)), "the bookmarks that could not be cleared are reported");
	});

	private sealed class RefusingBookmarkStore : IBookmarkStore
	{
		public bool TrySave(DocumentUri documentUri, IReadOnlyList<int> bookmarkLineNumbers) => false;

		public bool TryLoad(DocumentUri documentUri, out IReadOnlyList<int> bookmarkLineNumbers)
		{
			bookmarkLineNumbers = [];

			return true;
		}

		public bool TryRename(DocumentUri oldDocumentUri, DocumentUri newDocumentUri) => false;
	}

	[TestMethod]
	public void ARenamedFile_KeepsItsBookmarks_AndTheTabFollows() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ExplorerViewModel explorer = await ReadyAsync(studio);
		var bookmarks = studio.Services.GetRequiredService<IBookmarkStore>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string extra = Path.Combine(studio.ScriptFolder, "Extra.txt");
		string renamed = Path.Combine(studio.ScriptFolder, "Renamed.txt");

		_ = await documents.OpenAsync(extra);

		Assert.IsTrue(bookmarks.TrySave(DocumentUri.FromLocalPath(extra), [2, 3]));

		FileOperationResult result = await explorer.Operations.Service.RenameAsync(extra, "Renamed.txt", CancellationToken.None);

		Assert.AreEqual(FileOperationOutcome.Completed, result.Outcome, result.Message);
		Assert.IsTrue(File.Exists(renamed));

		Assert.IsTrue(bookmarks.TryLoad(DocumentUri.FromLocalPath(renamed), out IReadOnlyList<int> moved));
		CollectionAssert.AreEqual(new[] { 2, 3 }, moved.ToArray(), "A renamed file keeps its bookmarks.");
		Assert.IsTrue(bookmarks.TryLoad(DocumentUri.FromLocalPath(extra), out IReadOnlyList<int> old));
		Assert.AreEqual(0, old.Count);
		Assert.IsTrue(documents.Layout.Groups.SelectMany(static group => group.Tabs).Any(tab => tab.DocumentUri.LocalPath == renamed), "The tab follows the file.");
	});

	[TestMethod]
	public void ADeletedFile_ClearsItsBookmarks_AndADeletedFolderThoseOfItsFiles() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StartAsync(messages, new RecordingBin());

		ExplorerViewModel explorer = await ReadyAsync(studio);
		var bookmarks = studio.Services.GetRequiredService<IBookmarkStore>();
		string more = Path.Combine(studio.ScriptFolder, "Inc", "More.txt");

		Assert.IsTrue(bookmarks.TrySave(DocumentUri.FromLocalPath(more), [1]));
		Assert.IsTrue(await explorer.Operations.DeleteAsync([Path.Combine(studio.ScriptFolder, "Inc")]));

		Assert.IsTrue(bookmarks.TryLoad(DocumentUri.FromLocalPath(more), out IReadOnlyList<int> left));
		Assert.AreEqual(0, left.Count);
	});

	// Parity recheck P11: a file made in the explorer starts with the header comment of a file made by File > New File, and its undo still removes it.
	[TestMethod]
	public void ANewFileOfTheExplorer_StartsWithTheHeaderComment_AndAFileOfNoLanguageStaysEmpty() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string made = Path.Combine(studio.ScriptFolder, "WithHeader.txt");
		string picture = Path.Combine(studio.ScriptFolder, "Picture.png");

		Assert.AreEqual(FileOperationOutcome.Completed, (await explorer.Operations.Service.CreateAsync(studio.ScriptFolder, "WithHeader.txt", isFolder: false, CancellationToken.None)).Outcome);
		Assert.AreEqual(FileOperationOutcome.Completed, (await explorer.Operations.Service.CreateAsync(studio.ScriptFolder, "Picture.png", isFolder: false, CancellationToken.None)).Outcome);

		string text = File.ReadAllText(made);

		Assert.AreEqual("; FILE: \\WithHeader.txt\r\n", text, "The path below the script folder, as WinForms wrote it (review S7).");
		Assert.AreEqual(0, new FileInfo(picture).Length, "A file that no language owns has no comment style, so it stays empty.");

		_ = await explorer.UndoAsync();
		_ = await explorer.UndoAsync();

		Assert.IsFalse(File.Exists(picture));
		Assert.IsFalse(File.Exists(made), "The undo of a create removes a file that holds only its header.");
	});

	[TestMethod]
	public void TheUndo_RevertsACreateAndARename() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string made = Path.Combine(studio.ScriptFolder, "Made.txt");
		string extra = Path.Combine(studio.ScriptFolder, "Extra.txt");
		string renamed = Path.Combine(studio.ScriptFolder, "Renamed.txt");

		FileOperationResult created = await explorer.Operations.Service.CreateAsync(studio.ScriptFolder, "Made.txt", isFolder: false, CancellationToken.None);

		Assert.AreEqual(FileOperationOutcome.Completed, created.Outcome);
		Assert.IsTrue(File.Exists(made));

		_ = await explorer.Operations.Service.RenameAsync(extra, "Renamed.txt", CancellationToken.None);

		Assert.IsTrue(File.Exists(renamed));

		_ = await explorer.UndoAsync();

		Assert.IsTrue(File.Exists(extra));
		Assert.IsFalse(File.Exists(renamed));

		_ = await explorer.UndoAsync();

		Assert.IsFalse(File.Exists(made), "The undo of a create removes the empty file.");

		_ = await explorer.RedoAsync();

		Assert.IsTrue(File.Exists(made));
	});

	[TestMethod]
	public void UndoAndRedoFileOperation_AreUnavailableUntilTheHistoryHasAnEntry_AndTheSurfacesAreToldWhenItChanges() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ExplorerViewModel explorer = await ReadyAsync(studio);
		var host = studio.Services.GetRequiredService<CommandHost>();
		var changed = new List<string?>();

		host.Runner.CommandStateChanged += (_, e) => changed.Add(e.CommandId);

		Assert.IsFalse(host.CanRun(StudioCommandIds.ExplorerUndo), "There is no file operation to undo yet.");
		Assert.IsFalse(host.CanRun(StudioCommandIds.ExplorerRedo));
		Assert.IsNotNull(host.Runner.GetUnavailableReason(StudioCommandIds.ExplorerUndo), "The command says why.");

		_ = await explorer.Operations.Service.CreateAsync(studio.ScriptFolder, "Made.txt", isFolder: false, CancellationToken.None);

		// The entry is recorded on a pool thread and the notice is posted to the dispatcher after it, so the test waits for the notice of a history that holds the entry, and reads the rest after it.
		await WpfTestHost.WaitUntilAsync(() => changed.Contains(StudioCommandIds.ExplorerUndo) && host.CanRun(StudioCommandIds.ExplorerUndo), "The surfaces are told that Undo changed");

		Assert.IsTrue(host.CanRun(StudioCommandIds.ExplorerUndo), "Undo is available after an operation.");
		Assert.IsFalse(host.CanRun(StudioCommandIds.ExplorerRedo), "A redo waits for an undo.");

		changed.Clear();

		// The history holds the entry of the creation while the operation still runs, and an undo then is refused (OperationInProgress): it is asked again until the operation has ended.
		UndoResult undone = await explorer.UndoAsync();

		for (int attempt = 0; attempt < 100 && undone.Outcome == UndoOutcome.Refused; attempt++)
		{
			await Task.Delay(50);

			undone = await explorer.UndoAsync();
		}

		Assert.AreEqual(UndoOutcome.Applied, undone.Outcome, undone.Message);

		await WpfTestHost.WaitUntilAsync(() => changed.Contains(StudioCommandIds.ExplorerRedo) && host.CanRun(StudioCommandIds.ExplorerRedo), "The surfaces are told that Redo changed");

		Assert.IsTrue(host.CanRun(StudioCommandIds.ExplorerRedo), "Redo is available after an undo.");
		Assert.IsFalse(host.CanRun(StudioCommandIds.ExplorerUndo), "The one operation was undone.");

		_ = await explorer.RedoAsync();

		await WpfTestHost.WaitUntilAsync(() => host.CanRun(StudioCommandIds.ExplorerUndo), "Undo is available again after the redo");

		Assert.IsFalse(host.CanRun(StudioCommandIds.ExplorerRedo));
	});

	[TestMethod]
	public void ACreatedFile_OpensInATab_AndACreatedFolderDoesNot() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ExplorerViewModel explorer = await ReadyAsync(studio);
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string made = Path.Combine(studio.ScriptFolder, "Made.txt");

		_ = await explorer.Operations.Service.CreateAsync(studio.ScriptFolder, "Made.txt", isFolder: false, CancellationToken.None);
		_ = await explorer.Operations.Service.CreateAsync(studio.ScriptFolder, "Fresh", isFolder: true, CancellationToken.None);

		await WpfTestHost.WaitUntilAsync(() => documents.Layout.Groups.SelectMany(static group => group.Tabs).Any(tab => tab.DocumentUri.LocalPath == made), "the new file opens");

		Assert.IsFalse(documents.Layout.Groups.SelectMany(static group => group.Tabs).Any(tab => tab.DocumentUri.LocalPath == Path.Combine(studio.ScriptFolder, "Fresh")));
	});

	[TestMethod]
	public void ACopyIntoAFolderWithTheSameName_AsksOnce_AndKeepBothKeepsBothFiles() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(0);

		await using StudioHarness studio = await StartAsync(messages);

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string inc = Path.Combine(studio.ScriptFolder, "Inc");

		File.WriteAllText(Path.Combine(inc, "Extra.txt"), "other\r\n");

		FileOperationResult result = await explorer.Operations.Service.TransferAsync([Path.Combine(studio.ScriptFolder, "Extra.txt")], inc, FileTransferMode.Copy, CancellationToken.None);

		Assert.AreEqual(FileOperationOutcome.Completed, result.Outcome, result.Message);
		Assert.AreEqual(1, messages.Questions.Count, "One question for all conflicts.");
		Assert.AreEqual(3, messages.Questions.Single().CustomButtons!.Count);
		Assert.IsTrue(File.Exists(Path.Combine(inc, "Extra copy.txt")));
		Assert.AreEqual("other\r\n", File.ReadAllText(Path.Combine(inc, "Extra.txt")));
	});

	[TestMethod]
	public void AConflictThatTheUserCancels_ChangesNothing() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		messages.EnqueueChoice(2);

		await using StudioHarness studio = await StartAsync(messages);

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string inc = Path.Combine(studio.ScriptFolder, "Inc");

		File.WriteAllText(Path.Combine(inc, "Extra.txt"), "other\r\n");

		FileOperationResult result = await explorer.Operations.Service.TransferAsync([Path.Combine(studio.ScriptFolder, "Extra.txt")], inc, FileTransferMode.Move, CancellationToken.None);

		Assert.AreEqual(FileOperationOutcome.Canceled, result.Outcome);
		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Extra.txt")));
		Assert.AreEqual("other\r\n", File.ReadAllText(Path.Combine(inc, "Extra.txt")));
	});

	[TestMethod]
	public void ShowAllFiles_ChangesTheTree_WithoutLosingTheExpansionOrTheSelection() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Inc", "notes.md"), "x");

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string inc = Path.Combine(studio.ScriptFolder, "Inc");
		string more = Path.Combine(inc, "More.txt");

		await explorer.Controller.ExpandAsync(inc);
		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("More.txt"), "the folder is read");

		explorer.Controller.SelectKeys([more]);
		explorer.ShowAllFiles = true;

		await WpfTestHost.WaitUntilAsync(() => Labels(explorer).Contains("notes.md"), "the unowned file shows");

		CollectionAssert.Contains(Labels(explorer), "More.txt", "The folder stays open.");
		CollectionAssert.AreEqual(new[] { more }, explorer.Controller.SelectedKeys.ToArray(), "The selection stays.");

		explorer.ShowAllFiles = false;

		await WpfTestHost.WaitUntilAsync(() => !Labels(explorer).Contains("notes.md"), "the unowned file hides again");
		CollectionAssert.Contains(Labels(explorer), "More.txt");
	});

	[TestMethod]
	public void TheChoices_SurviveAReopen_TheModeAndTheOpenFolders() => WpfTestHost.RunAsync(async () =>
	{
		string root;

		await using (StudioHarness first = await StartAsync())
		{
			ExplorerViewModel explorer = await ReadyAsync(first);

			await explorer.Controller.ExpandAsync(Path.Combine(first.ScriptFolder, "Inc"));

			explorer.ShowAllFiles = true;

			await explorer.SaveStateAsync();

			root = await first.StopAsync();
		}

		await using StudioHarness second = await StartAsync(existingRoot: root);

		var restored = second.Services.GetRequiredService<ExplorerViewModel>();

		await WpfTestHost.WaitUntilAsync(() => restored.ShowAllFiles && Labels(restored).Contains("More.txt"), "the mode and the open folder come back");

		Assert.IsTrue(File.Exists(Path.Combine(root, ".tide", "state", "explorer.json")));
	});

	[TestMethod]
	public void AFileWithProblems_ShowsABadge_AndSoDoTheFoldersAboveIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ExplorerViewModel explorer = await ReadyAsync(studio);
		var problems = studio.Services.GetRequiredService<ProblemsService>();
		var badges = studio.Services.GetRequiredService<ExplorerProblemBadges>();
		string more = Path.Combine(studio.ScriptFolder, "Inc", "More.txt");
		string extra = Path.Combine(studio.ScriptFolder, "Extra.txt");

		problems.SetProblems("Build", [
			new ScriptProblem(more, new(new(0, 0), new(0, 2)), DiagnosticSeverity.Error, "broken", "Build"),
			new ScriptProblem(more, new(new(0, 0), new(0, 2)), DiagnosticSeverity.Warning, "careful", "Build"),
			new ScriptProblem(extra, new(new(1, 0), new(1, 2)), DiagnosticSeverity.Warning, "careful", "Build"),
			new ScriptProblem(extra, new(new(2, 0), new(2, 2)), DiagnosticSeverity.Information, "fyi", "Build")]);

		Assert.AreEqual("1", badges.GetDecoration(more)?.Badge, "The number of errors when there are any.");
		StringAssert.Contains(badges.GetDecoration(more)?.Tooltip, "1 errors, 1 warnings");
		Assert.AreEqual("1", badges.GetDecoration(extra)?.Badge, "Else the number of warnings; a message counts for nothing.");
		Assert.IsNull(badges.GetDecoration(Path.Combine(studio.ScriptFolder, "Script.txt")));
		Assert.AreEqual("1", badges.GetDecoration(Path.Combine(studio.ScriptFolder, "Inc"))?.Badge, "A folder shows the errors of the files below it.");
		Assert.AreEqual("1", badges.GetDecoration(studio.ScriptFolder)?.Badge, "The folder above shows the sum of the files below it, whatever the depth.");
		StringAssert.Contains(badges.GetDecoration(studio.ScriptFolder)?.Tooltip, "1 errors, 2 warnings");

		problems.SetProblems("Build", []);

		Assert.IsNull(badges.GetDecoration(more));
		await Task.CompletedTask;
	});

	[TestMethod]
	public void ARequiredFile_SaysSoInItsTooltip_AndOtherFilesDoNot() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		ExplorerViewModel explorer = await ReadyAsync(studio);
		TreeListRow[] rows = [.. explorer.Controller.GetRows(0, explorer.Controller.RowCount)];

		StringAssert.Contains(rows.Single(static row => row.Descriptor.Label == "Script.txt").Descriptor.Tooltip, "engine needs");
		StringAssert.Contains(rows.Single(static row => row.Descriptor.Label == "English.txt").Descriptor.Tooltip, "engine needs");
		Assert.IsFalse(rows.Single(static row => row.Descriptor.Label == "Extra.txt").Descriptor.Tooltip?.Contains("engine needs") == true);
		await Task.CompletedTask;
	});

	[TestMethod]
	public void TheToolbar_HasTheSevenCommandsOfT29_AllInTheCatalog_AndTheMainToolbarHasNoneOfThem() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		_ = await ReadyAsync(studio);

		var host = studio.Services.GetRequiredService<CommandHost>();
		var surfaces = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.Workbench.StudioSurfaceHost>();

		System.Windows.Controls.ToolBar? toolbar = surfaces.CreateToolbar(ExplorerCommands.ToolbarName);

		Assert.IsNotNull(toolbar);
		Assert.AreEqual(7, toolbar.Items.OfType<System.Windows.Controls.Button>().Count() + toolbar.Items.OfType<System.Windows.Controls.Primitives.ToggleButton>().Count(), "New File, New Folder, Refresh, Collapse All, Reveal Active File, Show All Files, Open Containing Folder.");

		foreach (string id in ExplorerCommands.CommandIds)
			Assert.IsTrue(host.Catalog.Descriptors.Any(descriptor => descriptor.Id == id), id + " is in the catalog (so the palette lists it).");

		await Task.CompletedTask;
	});

	[TestMethod]
	public void ACutAndPasteOfARequiredFile_AsksTheMoveQuestionToo_AndNoLeavesItWhereItIs() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No, MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StartAsync(messages);

		ExplorerViewModel explorer = await ReadyAsync(studio);
		var clipboard = new MemoryClipboard();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");
		string inc = Path.Combine(studio.ScriptFolder, "Inc");

		explorer.UseClipboard(clipboard);
		explorer.Controller.SelectKeys([script]);
		await explorer.RunClipboardAsync(TreeListClipboardKind.Cut);

		explorer.Controller.SelectKeys([inc]);
		await explorer.RunClipboardAsync(TreeListClipboardKind.Paste);

		Assert.AreEqual(1, messages.Questions.Count);
		StringAssert.Contains(messages.Questions[0].Message, "Script.txt");
		Assert.AreEqual(MessageBoxDefaultButton.Button2, messages.Questions[0].DefaultButton, "No is the default.");
		Assert.IsTrue(File.Exists(script), "No keeps the file where it is.");
		Assert.IsNotNull(clipboard.Snapshot, "The cut is still on the clipboard.");

		await explorer.RunClipboardAsync(TreeListClipboardKind.Paste);

		Assert.IsFalse(File.Exists(script), "Yes moves it.");
		Assert.IsTrue(File.Exists(Path.Combine(inc, "Script.txt")));
		Assert.AreEqual(2, messages.Questions.Count);
	});

	[TestMethod]
	public void ACopyOfARequiredFile_AndACutOfAnOrdinaryOne_AskNothing() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox();

		await using StudioHarness studio = await StartAsync(messages);

		ExplorerViewModel explorer = await ReadyAsync(studio);
		string inc = Path.Combine(studio.ScriptFolder, "Inc");

		explorer.UseClipboard(new MemoryClipboard());

		explorer.Controller.SelectKeys([Path.Combine(studio.ScriptFolder, "Script.txt")]);
		await explorer.RunClipboardAsync(TreeListClipboardKind.Copy);
		explorer.Controller.SelectKeys([inc]);
		await explorer.RunClipboardAsync(TreeListClipboardKind.Paste);

		explorer.Controller.SelectKeys([Path.Combine(studio.ScriptFolder, "Extra.txt")]);
		await explorer.RunClipboardAsync(TreeListClipboardKind.Cut);
		explorer.Controller.SelectKeys([inc]);
		await explorer.RunClipboardAsync(TreeListClipboardKind.Paste);

		Assert.AreEqual(0, messages.Questions.Count);
		Assert.IsTrue(File.Exists(Path.Combine(inc, "Script.txt")));
		Assert.IsTrue(File.Exists(Path.Combine(studio.ScriptFolder, "Script.txt")), "A copy leaves the original.");
		Assert.IsTrue(File.Exists(Path.Combine(inc, "Extra.txt")));
		Assert.IsFalse(File.Exists(Path.Combine(studio.ScriptFolder, "Extra.txt")));
	});

	[TestMethod]
	public void TheMoveQuestionOfADrag_IsTheSameOne_AsksOnlyForRequiredFiles() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No);

		await using StudioHarness studio = await StartAsync(messages);

		ExplorerViewModel explorer = await ReadyAsync(studio);

		// The drop of the tree calls this hook before it moves anything.
		Assert.IsTrue(await explorer.Operations.ConfirmMoveAsync([Path.Combine(studio.ScriptFolder, "Extra.txt")], CancellationToken.None));
		Assert.AreEqual(0, messages.Questions.Count);
		Assert.IsFalse(await explorer.Operations.ConfirmMoveAsync([studio.ScriptFolder], CancellationToken.None), "A folder that holds required files asks, and No stops the move.");
		StringAssert.Contains(messages.Questions.Single().Message, "Script.txt");
	});

	private sealed class MemoryClipboard : IFileClipboard
	{
		public FileClipboardSnapshot? Snapshot { get; private set; }

		public Task SetAsync(FileClipboardSnapshot snapshot, CancellationToken cancellationToken)
		{
			Snapshot = snapshot;

			return Task.CompletedTask;
		}

		public Task<FileClipboardSnapshot?> GetAsync(CancellationToken cancellationToken)
			=> Task.FromResult(Snapshot);

		public Task ClearAsync(CancellationToken cancellationToken)
		{
			Snapshot = null;

			return Task.CompletedTask;
		}
	}

	private sealed class RecordingBin : IRecycleBin
	{
		public List<string> Moved { get; } = [];

		public bool Available { get; init; } = true;

		public bool CanRecycle(string path)
			=> Available;

		public void Move(string path)
		{
			Moved.Add(path);

			if (File.Exists(path))
				File.Delete(path);
			else
				Directory.Delete(path, recursive: true);
		}
	}
}
