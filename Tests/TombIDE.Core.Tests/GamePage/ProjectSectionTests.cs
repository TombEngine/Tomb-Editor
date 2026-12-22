using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Utilities;
using TombIDE.Fixtures;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Switcher;
using TombIDE.Presentation.StartPage;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The Project section of the Game page: the name with Rename Project..., the launcher with Rename Launcher..., and the folders as read-only rows with
/// Open and Change... where the engine allows it.
/// </summary>
[TestClass]
public class ProjectSectionTests
{
	private GamePageHarness _harness = null!;

	[TestInitialize]
	public void CreateHarness()
		=> _harness = new GamePageHarness();

	[TestCleanup]
	public void DisposeHarness()
		=> _harness.Dispose();

	[TestMethod]
	public async Task APathInsideTheProjectReadsWithAMutedPrefixAndAPathOutsideItIsShownInFull()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng, "Sunken Vault");

		LocationRowViewModel project = page.Project.Locations.Single(static row => row.Kind == GameLocationKind.Project);

		Assert.AreEqual(page.Session.Root, project.Path);
		Assert.AreEqual(string.Empty, project.Prefix, "The project folder has no prefix: it is the folder that the prefix names.");
		Assert.AreEqual(page.Session.Root, project.FullPath);

		LocationRowViewModel engine = page.Project.Locations.Single(static row => row.Kind == GameLocationKind.EngineFolder);

		Assert.AreEqual("TombIDE.Shell.Game.Location.ProjectPrefix\\", engine.Prefix);
		Assert.AreEqual("Engine", engine.Path);
		Assert.AreEqual(Path.Combine(page.Session.Root, "Engine"), engine.FullPath, "The tooltip and Copy Full Path have the full path.");
		Assert.IsFalse(engine.CanChange, "The engine folder never changes.");
		Assert.IsFalse(engine.IsFixed, "It has neither Change... nor the word Fixed.");
		Assert.AreEqual("TombIDE.Shell.Game.Location.Levels", page.Project.Locations.Single(static row => row.Kind == GameLocationKind.Levels).Label);
	}

	[TestMethod]
	public async Task AFolderWhoseNameStartsWithTwoDotsIsInsideTheProject_NotTakenForAFolderAbove()
	{
		FixtureProject fixture = _harness.Game.Workspace.CreateProject(EngineIds.Trng, new FixtureOptions { LevelsFolderName = "..x", WithExternalLevel = false }, "Dotted");

		GamePageViewModel page = await _harness.OpenAsync(fixture);

		LocationRowViewModel levels = page.Project.Locations.Single(static row => row.Kind == GameLocationKind.Levels);

		Assert.AreEqual("..x", levels.Path, "The folder is shown relative to the project, as every folder inside it.");
		Assert.AreEqual("TombIDE.Shell.Game.Location.ProjectPrefix\\", levels.Prefix);
	}

	[TestMethod]
	public async Task OpenShowsTheFolderAndCopyFullPathPutsItOnTheClipboard()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		LocationRowViewModel levels = page.Project.Locations.Single(static row => row.Kind == GameLocationKind.Levels);

		levels.OpenCommand.Execute(null);
		levels.CopyCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { levels.FullPath }, _harness.Parts.Starter.Folders);
		CollectionAssert.AreEqual(new[] { levels.FullPath }, _harness.Parts.Clipboard.Texts);

		_harness.Parts.Starter.Failure = new IOException("no explorer");

		levels.OpenCommand.Execute(null);

		Assert.AreEqual(1, _harness.Parts.Prompts.Errors.Count, "A folder that cannot be shown is told.");
		Assert.AreEqual("TombIDE.Shell.Game.ShowFailed(" + levels.FullPath + ")", _harness.Parts.Prompts.Errors[0], "The text names the folder and never carries the message of the exception.");
	}

	[TestMethod]
	public async Task OpenLogOpensTheLogThatTheGameWroteLast_EvenWhenThePageHasNotReadItYet()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Ten);
		GameLogViewModel log = page.Project.Log;
		ShellCommand command = _harness.Parts.Shell.Commands.Find(GameCommandIds.OpenLog) ?? throw new AssertFailedException("The Command Center has no entry for the log.");

		Assert.IsFalse(log.HasLog);
		Assert.AreEqual("TombIDE.Shell.Game.Log.None", log.NoLogText, "The row says that the game has written no log.");
		Assert.IsTrue(command.CanRun, "Open Log reads the logs when it runs, so it never waits for the page to read them.");

		await log.OpenCommand.ExecuteAsync(null);

		Assert.AreEqual(0, _harness.Parts.Starter.Files.Count, "There is no log to open.");
		Assert.AreEqual("TombIDE.Shell.Game.Log.None", _harness.Parts.StatusBar.Message, "The status bar says why nothing opened.");

		// The game ran for the first time after the page read the logs: Open Log opens the log of that run.
		var monday = new DateTime(2026, 3, 2, 10, 0, 0, DateTimeKind.Utc);
		string older = WriteLog("older.txt", monday);
		string newer = WriteLog("newer.txt", monday.AddHours(1));

		await log.OpenCommand.ExecuteAsync(null);

		Assert.AreEqual(1, _harness.Parts.Starter.Files.Count);
		Assert.IsTrue(FolderPaths.IsSame(newer, _harness.Parts.Starter.Files[0]));
		Assert.IsTrue(FolderPaths.IsSame(newer, log.FullPath), "The row follows what the command found.");
		Assert.AreEqual(string.Empty, log.NoLogText);
		Assert.IsTrue(File.Exists(older), "Opening a log changes no log.");
	}

	[TestMethod]
	public async Task OpenLogOpensTheReportOfACrash_NotTheMemoryDumpWrittenWithIt()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		var crash = new DateTime(2026, 3, 2, 10, 0, 0, DateTimeKind.Utc);
		string report = WriteEngineFile("Last_Crash_1.txt", crash);
		_ = WriteEngineFile("Last_Crash_1.mem", crash.AddSeconds(1));

		await page.Project.Log.OpenCommand.ExecuteAsync(null);

		Assert.AreEqual(1, _harness.Parts.Starter.Files.Count);
		Assert.IsTrue(FolderPaths.IsSame(report, _harness.Parts.Starter.Files[0]), "A text editor shows the report; the dump is binary.");
		Assert.IsTrue(FolderPaths.IsSame(report, page.Project.Log.FullPath));
	}

	[TestMethod]
	public async Task ALogThatCannotBeOpenedIsToldByItsPath_AndLogsDeletedSinceThePageReadThemAreNotOpened()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Ten);
		GameLogViewModel log = page.Project.Log;
		string path = WriteLog("run.txt", DateTime.UtcNow);

		await page.RefreshAsync();

		_harness.Parts.Starter.Failure = new IOException("no program for .txt");

		await log.OpenCommand.ExecuteAsync(null);

		Assert.AreEqual(1, _harness.Parts.Prompts.Errors.Count);
		Assert.IsTrue(_harness.Parts.Prompts.Errors[0].StartsWith("TombIDE.Shell.Game.Log.OpenFailed(", StringComparison.Ordinal), "The text names the file and never carries the message of the exception.");
		StringAssert.Contains(_harness.Parts.Prompts.Errors[0], Path.GetFileName(path));

		_harness.Parts.Starter.Failure = null;
		File.Delete(path);

		await log.OpenCommand.ExecuteAsync(null);

		Assert.AreEqual(0, _harness.Parts.Starter.Files.Count, "A log that is gone is not opened.");
		Assert.IsFalse(log.HasLog, "The row follows what the command found.");
		Assert.AreEqual("TombIDE.Shell.Game.Log.None", _harness.Parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task RenameProjectGoesThroughTheDialogOfTheShell()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng, "Sunken Vault");

		Assert.AreEqual("Sunken Vault", page.Project.ProjectName);

		_harness.Parts.Dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Drowned Vault";

			return true;
		};

		page.Project.RenameProjectCommand.Execute(null);

		await WaitAsync(() => page.Project.ProjectName == "Drowned Vault");

		Assert.AreEqual("Drowned Vault", _harness.Session.Name);
		Assert.AreEqual(1, _harness.Parts.Dialogs.RenameDialogs.Count);
	}

	[TestMethod]
	public async Task RenameLauncherChangesTheFileNameAndUndoNamesItBack()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		Assert.AreEqual("PLAY.exe", page.Project.LauncherFileName);

		_harness.Parts.Dialogs.LauncherRenameAnswer = dialog =>
		{
			Assert.AreEqual("PLAY", dialog.Name, "The dialog opens with the name that the launcher has.");
			Assert.AreEqual(".exe", dialog.NameSuffix);
			Assert.IsFalse(dialog.CanAccept, "Nothing changes, so there is nothing to accept.");

			dialog.Name = "Cool: Game";

			Assert.IsTrue(dialog.CanAccept);
			Assert.AreEqual("TombIDE.Shell.Rename.Launcher.Line(PLAY.exe|Cool Game.exe)", dialog.Sections[0].Lines[0].Text);

			return true;
		};

		page.Project.RenameLauncherCommand.Execute(null);

		// The file is renamed on a pool thread before the page refreshes and reports: wait for the report, the end of the rename, not for the file.
		await WaitAsync(() => _harness.Parts.StatusBar.Message == "TombIDE.Shell.Rename.Launcher.Done(PLAY.exe|Cool Game.exe)");

		Assert.AreEqual("Cool Game.exe", page.Project.LauncherFileName);

		Assert.IsTrue(File.Exists(Path.Combine(_harness.Project.Root, "Cool Game.exe")));
		Assert.IsFalse(File.Exists(Path.Combine(_harness.Project.Root, "PLAY.exe")));
		Assert.AreEqual("TombIDE.Shell.Rename.Launcher.Done(PLAY.exe|Cool Game.exe)", _harness.Parts.StatusBar.Message);
		Assert.AreEqual(Path.Combine(_harness.Project.Root, "Cool Game.exe"), _harness.Project.FindProjectLauncher(), "The launcher is found under its new name.");

		await _harness.UndoAsync();

		Assert.AreEqual("PLAY.exe", page.Project.LauncherFileName);
	}

	[TestMethod]
	public async Task ARenameThatTheFileSystemRefusesNamesTheLauncherAndNeverTheTextOfTheException()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		_harness.Parts.Dialogs.LauncherRenameAnswer = dialog =>
		{
			dialog.Name = "Cool Game";

			return true;
		};

		// The launcher is running: the file cannot be moved.
		using (var held = new FileStream(Path.Combine(_harness.Project.Root, "PLAY.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
		{
			page.Project.RenameLauncherCommand.Execute(null);

			await WaitAsync(() => _harness.Parts.Prompts.Errors.Count == 1);
		}

		Assert.AreEqual("TombIDE.Shell.Rename.Launcher.ErrorFailed(PLAY.exe)", _harness.Parts.Prompts.Errors.Single());
		Assert.AreEqual("PLAY.exe", page.Project.LauncherFileName, "The launcher stays where it is.");
	}

	[TestMethod]
	public async Task TheRenameDialogRefusesTheNamesOfTheEngineAndOfOtherFilesWithTheirReasons()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		// A file of the project folder is in the way of the name; a name that is no name for a file is refused too.
		File.WriteAllText(Path.Combine(_harness.Project.Root, "Other.exe"), "x");

		var seen = new List<(string Line, bool CanAccept)>();

		_harness.Parts.Dialogs.LauncherRenameAnswer = dialog =>
		{
			foreach (string name in new[] { string.Empty, "tomb4", "Other", "Aux" })
			{
				dialog.Name = name;

				seen.Add((dialog.Line, dialog.CanAccept));
			}

			return false;
		};

		page.Project.RenameLauncherCommand.Execute(null);

		await WaitAsync(() => seen.Count == 4);

		Assert.AreEqual("TombIDE.Shell.Rename.Launcher.ErrorEmpty", seen[0].Line);
		Assert.AreEqual("TombIDE.Shell.Rename.Launcher.ErrorEngine(tomb4.exe)", seen[1].Line);
		StringAssert.StartsWith(seen[2].Line, "TombIDE.Shell.Rename.Launcher.ErrorTaken", "A file of the project folder is in the way.");
		StringAssert.StartsWith(seen[3].Line, "TombIDE.Shell.Rename.Launcher.ErrorInvalid", "The name of a device is not a name for a file.");
		Assert.IsTrue(seen.All(static entry => !entry.CanAccept));
	}

	[TestMethod]
	public async Task ChangingTheLevelsFolderAsksOnceShowsWhatLeavesTheListAndRestartsTheStudio()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		string folder = Path.Combine(_harness.Project.Root, "Other Levels");

		_ = Directory.CreateDirectory(folder);

		_harness.Parts.Dialogs.PickedFolder = folder;

		int studios = _harness.Parts.Studios.Created.Count;

		page.Project.Locations.Single(static row => row.Kind == GameLocationKind.Levels).ChangeCommand!.Execute(null);

		// The project takes the folder before the studio starts again and the page reports: wait for the report, the end of the change.
		await WaitAsync(() => _harness.Parts.StatusBar.Message == "TombIDE.Shell.Game.Folder.Done.Levels(" + folder + ")");

		Assert.AreEqual(folder, _harness.Project.LevelsDirectory);

		Assert.AreEqual(1, _harness.Parts.Prompts.Confirmations.Count, "One question, with the summary.");
		StringAssert.Contains(_harness.Parts.Prompts.Confirmations[0], "TombIDE.Shell.Game.Folder.Summary.Levels");
		StringAssert.Contains(_harness.Parts.Prompts.Confirmations[0], "TombIDE.Shell.Game.Folder.RestartsStudio");
		Assert.AreEqual(studios + 1, _harness.Parts.Studios.Created.Count, "The studio of the project starts again.");
		Assert.AreEqual("Other Levels", page.Project.Locations.Single(static row => row.Kind == GameLocationKind.Levels).Path);
		Assert.AreEqual("TombIDE.Shell.Game.Folder.Done.Levels(" + folder + ")", _harness.Parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task AFolderThatIsNotConfirmedOrIsRefusedChangesNothing()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		string before = _harness.Project.LevelsDirectory;
		string folder = Path.Combine(_harness.Project.Root, "Other Levels");

		_ = Directory.CreateDirectory(folder);

		_harness.Parts.Dialogs.PickedFolder = folder;
		_harness.Parts.Prompts.ConfirmAnswer = false;

		LocationRowViewModel levels = page.Project.Locations.Single(static row => row.Kind == GameLocationKind.Levels);

		levels.ChangeCommand!.Execute(null);

		await WaitAsync(() => _harness.Parts.Prompts.Confirmations.Count == 1);

		Assert.AreEqual(before, _harness.Project.LevelsDirectory, "The user said no.");

		// A script folder that has no main script of the engine is refused with the reason, before anything is asked.
		_harness.Parts.Prompts.ConfirmAnswer = true;

		page.Project.Locations.Single(static row => row.Kind == GameLocationKind.Script).ChangeCommand!.Execute(null);

		await WaitAsync(() => _harness.Parts.Prompts.Errors.Count == 1);

		StringAssert.Contains(_harness.Parts.Prompts.Errors[0], "TombIDE.Shell.Game.Folder.Error.MainScriptMissing");
		Assert.AreEqual(1, _harness.Parts.Prompts.Confirmations.Count, "Nothing was asked for a folder that is refused.");
	}

	[TestMethod]
	public async Task RenamingTheProjectFolderMovesTheLauncherOfTheSwitcherAndTheStartPageRows()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng, "Sunken Vault");

		SwitcherProjectViewModel row = _harness.Parts.Switcher.Entries.OfType<SwitcherProjectViewModel>().Single();

		await row.LauncherLoaded;

		string oldLauncher = Path.Combine(_harness.Session.Root, "PLAY.exe");

		Assert.AreEqual(oldLauncher, row.LauncherPath);

		_harness.Parts.Dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Drowned Vault";

			return true;
		};

		await RenameProjectAsync(page);

		string newLauncher = Path.Combine(_harness.Session.Root, "PLAY.exe");

		Assert.AreNotEqual(oldLauncher, newLauncher, "The folder was renamed with the project.");
		Assert.IsTrue(File.Exists(newLauncher));
		Assert.IsFalse(File.Exists(oldLauncher));
		Assert.AreEqual(newLauncher, row.LauncherPath);
		Assert.AreEqual("Drowned Vault", row.Name);
		Assert.AreEqual(_harness.Session.Root, row.Detail);

		StartPageProjectRow startRow = OpenStartPageRow();

		Assert.AreEqual(newLauncher, startRow.LauncherPath);
		Assert.AreEqual(_harness.Session.ProjectFile, startRow.ProjectFile);
		Assert.AreEqual(_harness.Session.ProjectFile, (await _harness.Parts.Recents.LoadAsync()).Single().ProjectFile, "The history follows the new file.");
	}

	[TestMethod]
	public async Task ARenameOfTheProjectFolderRaisesTheChangeOfTheListsOnlyWithTheLauncherOfTheNewFolder()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng, "Sunken Vault");

		await _harness.Session.SettledAsync();

		var seen = new List<(string Root, string? Launcher)>();

		_harness.Session.ListedDetailsChanged += (_, _) => seen.Add((_harness.Session.Root, _harness.Session.LauncherPath));

		_harness.Parts.Dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Drowned Vault";

			return true;
		};

		await RenameProjectAsync(page);

		Assert.IsTrue(seen.Count > 0);
		Assert.IsTrue(seen.All(static entry => entry.Launcher is not null && entry.Launcher.StartsWith(entry.Root, StringComparison.Ordinal)), "A list never gets the new folder with the launcher of the old one: " + string.Join("; ", seen));
	}

	[TestMethod]
	public async Task RenamingTheProjectWithoutTheFolderKeepsTheLauncherOfTheRows()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng, "Sunken Vault");

		SwitcherProjectViewModel row = _harness.Parts.Switcher.Entries.OfType<SwitcherProjectViewModel>().Single();

		await row.LauncherLoaded;

		string launcher = Path.Combine(_harness.Session.Root, "PLAY.exe");
		string folder = _harness.Session.Root;

		_harness.Parts.Dialogs.RenameAnswer = dialog =>
		{
			dialog.Sections.Single().Options.Single().IsChecked = false;
			dialog.Name = "Drowned Vault";

			return true;
		};

		await RenameProjectAsync(page);

		Assert.AreEqual(folder, _harness.Session.Root);
		Assert.AreEqual(launcher, row.LauncherPath);
		Assert.AreEqual(launcher, OpenStartPageRow().LauncherPath);
		Assert.AreEqual(_harness.Session.ProjectFile, OpenStartPageRow().ProjectFile);
		Assert.AreEqual(_harness.Session.ProjectFile, (await _harness.Parts.Recents.LoadAsync()).Single().ProjectFile);
	}

	[TestMethod]
	public async Task RenamingTheLauncherMovesTheLauncherOfTheSwitcherAndTheStartPageRowsAndUndoMovesThemBack()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		SwitcherProjectViewModel row = _harness.Parts.Switcher.Entries.OfType<SwitcherProjectViewModel>().Single();

		await row.LauncherLoaded;
		await _harness.Parts.StartPage.SettledAsync();

		string oldLauncher = Path.Combine(_harness.Project.Root, "PLAY.exe");
		string newLauncher = Path.Combine(_harness.Project.Root, "Cool Game.exe");

		Assert.AreEqual(oldLauncher, row.LauncherPath);
		Assert.AreEqual(oldLauncher, OpenStartPageRow().LauncherPath);

		_harness.Parts.Dialogs.LauncherRenameAnswer = dialog =>
		{
			dialog.Name = "Cool Game";

			return true;
		};

		await IdleAsync(page);

		page.Project.RenameLauncherCommand.Execute(null);

		await (page.Project.RenameLauncherCommand.ExecutionTask ?? Task.CompletedTask);
		await _harness.Parts.StartPage.SettledAsync();

		Assert.AreEqual("Cool Game.exe", page.Project.LauncherFileName);
		Assert.AreEqual(newLauncher, row.LauncherPath);
		Assert.AreEqual(newLauncher, OpenStartPageRow().LauncherPath);

		await _harness.UndoAsync();
		await _harness.Session.SettledAsync();
		await _harness.Parts.StartPage.SettledAsync();

		Assert.AreEqual(oldLauncher, row.LauncherPath);
		Assert.AreEqual(oldLauncher, OpenStartPageRow().LauncherPath);
	}

	// The rename runs from the command of the page, as the button does; the lists that follow it are waited for by their own tasks.
	private async Task RenameProjectAsync(GamePageViewModel page)
	{
		await IdleAsync(page);

		Assert.IsTrue(page.Project.RenameProjectCommand.CanExecute(null));

		page.Project.RenameProjectCommand.Execute(null);

		await (page.Project.RenameProjectCommand.ExecutionTask ?? Task.CompletedTask);
		await _harness.Session.SettledAsync();
		await _harness.Parts.StartPage.SettledAsync();
	}

	// The page is busy while it writes something; the command runs when it is idle, which is waited for by the state itself.
	private static async Task IdleAsync(GamePageViewModel page)
	{
		var idle = new TaskCompletionSource();

		void OnChanged(object? sender, EventArgs e)
		{
			if (page.Busy.IsIdle)
				_ = idle.TrySetResult();
		}

		page.Busy.Changed += OnChanged;

		try
		{
			if (!page.Busy.IsIdle)
				await idle.Task;
		}
		finally
		{
			page.Busy.Changed -= OnChanged;
		}
	}

	// Writes a log into the log folder of the engine of the project, as written at a time.
	private string WriteLog(string name, DateTime writtenUtc)
		=> WriteEngineFile(Path.Combine(_harness.Project.Engine.Logs.Folders[0], name), writtenUtc);

	// Writes a file below the engine folder of the project, as written at a time.
	private string WriteEngineFile(string relativePath, DateTime writtenUtc)
	{
		string path = Path.Combine(_harness.Project.EngineRoot, relativePath);

		_ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);

		File.WriteAllText(path, "log of " + relativePath);
		File.SetLastWriteTimeUtc(path, writtenUtc);

		return path;
	}

	private StartPageProjectRow OpenStartPageRow()
		=> _harness.Parts.StartPage.Items.OfType<StartPageProjectRow>().Single(static row => row.IsOpen);

	private static async Task WaitAsync(Func<bool> condition)
	{
		for (int attempt = 0; attempt < 1500 && !condition(); attempt++)
			await Task.Delay(20);

		Assert.IsTrue(condition(), "The page did not get there.");
	}
}
