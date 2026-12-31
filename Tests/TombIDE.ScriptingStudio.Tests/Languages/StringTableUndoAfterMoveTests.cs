using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.FileOperations;
using System.IO;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The undo of the string table after its document got another file: it changes the table and never the file from before.
/// </summary>
[TestClass]
public class StringTableUndoAfterMoveTests
{
	private const string Original = "[Strings]\r\nOne\r\nTwo\r\n";
	private const string Changed = "[Strings]\r\nOne\r\nZwei\r\n";

	[TestMethod]
	public void SaveAs_ThenUndoAndRedo_ChangeTheTableAndLeaveTheOldFileAlone() => WpfTestHost.RunAsync(async () =>
	{
		var dialogs = new FixedSavePath();
		await using StudioHarness studio = await StartAsync(dialogs);
		StringTableEditor table = await ChangeAndSaveAsync(studio);

		dialogs.Path = GermanPath(studio);
		await RunAsync(studio, StudioCommandIds.FileSaveAs);
		Assert.IsTrue(File.Exists(GermanPath(studio)));

		await AssertUndoAndRedoAsync(studio, table);

		Assert.AreEqual(Changed, File.ReadAllText(EnglishPath(studio)));
	});

	[TestMethod]
	public void SaveAsWithUnsavedChanges_ThenUndo_ChangesTheTable() => WpfTestHost.RunAsync(async () =>
	{
		var dialogs = new FixedSavePath();
		await using StudioHarness studio = await StartAsync(dialogs);
		StringTableEditor table = await ChangeAsync(studio);

		dialogs.Path = GermanPath(studio);
		await RunAsync(studio, StudioCommandIds.FileSaveAs);

		await AssertUndoAndRedoAsync(studio, table);

		Assert.AreEqual(Original, File.ReadAllText(EnglishPath(studio)));
	});

	[TestMethod]
	public void RenameInTheExplorer_ThenUndoAndRedo_ChangeTheTable() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FixedSavePath());
		StringTableEditor table = await ChangeAndSaveAsync(studio);

		await RenameAsync(studio);

		await AssertUndoAndRedoAsync(studio, table);
	});

	[TestMethod]
	public void RenameAndANewFileWithTheOldName_ThenUndo_LeavesTheNewFileAlone() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync(new FixedSavePath());
		StringTableEditor table = await ChangeAndSaveAsync(studio);

		await RenameAsync(studio);
		File.Copy(GermanPath(studio), EnglishPath(studio));

		await AssertUndoAndRedoAsync(studio, table);

		Assert.AreEqual(Changed, File.ReadAllText(EnglishPath(studio)));
	});

	private static Task<StudioHarness> StartAsync(IFileDialogs dialogs)
		=> StudioHarness.StartAsync(configure: services => services.AddSingleton(dialogs), seed: studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(EnglishPath(studio), Original);
		});

	private static string EnglishPath(StudioHarness studio)
		=> Path.Combine(studio.ScriptFolder, "English.txt");

	private static string GermanPath(StudioHarness studio)
		=> Path.Combine(studio.ScriptFolder, "German.txt");

	private static async Task<StringTableEditor> ChangeAsync(StudioHarness studio)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var table = (StringTableEditor)DocumentSession.EditorOf((await documents.OpenAsync(EnglishPath(studio)))!)!;

		table.ViewModel.CommitValue(table.ViewModel.Sections[0].Rows[1], "Zwei");
		Assert.AreEqual("Zwei", ShownText(table));
		return table;
	}

	private static async Task<StringTableEditor> ChangeAndSaveAsync(StudioHarness studio)
	{
		StringTableEditor table = await ChangeAsync(studio);

		await RunAsync(studio, StudioCommandIds.FileSave);
		Assert.AreEqual(Changed, File.ReadAllText(EnglishPath(studio)));
		return table;
	}

	private static async Task RenameAsync(StudioHarness studio)
	{
		FileOperationService operations = studio.Services.GetRequiredService<ExplorerViewModel>().Operations.Service;
		FileOperationResult result = await operations.RenameAsync(EnglishPath(studio), "German.txt", CancellationToken.None);

		Assert.AreEqual(FileOperationOutcome.Completed, result.Outcome);
		WpfTestHost.Flush();
	}

	private static async Task AssertUndoAndRedoAsync(StudioHarness studio, StringTableEditor table)
	{
		await RunAsync(studio, StudioCommandIds.EditUndo);
		Assert.AreEqual("Two", ShownText(table), "The undo changes the table.");

		await RunAsync(studio, StudioCommandIds.EditRedo);
		Assert.AreEqual("Zwei", ShownText(table), "The redo changes it again.");
	}

	private static string ShownText(StringTableEditor table)
		=> table.ViewModel.Sections[0].Rows[1].Text;

	private static async Task RunAsync(StudioHarness studio, string commandId)
	{
		CommandRunResult result = await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(commandId));

		Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, commandId);
		WpfTestHost.Flush();
	}

	private sealed class FixedSavePath : IFileDialogs
	{
		public string? Path { get; set; }

		public string? ChooseFileToOpen(string initialFolder, string filter)
			=> null;

		public string? ChooseSavePath(string initialFolder, string fileName, string filter)
			=> Path;
	}
}
