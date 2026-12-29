using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The list pane of the Level Manager: the rows in the order of the project file, the search that switches the reorder off, the reorder by keys and by a drop, the
/// actions of the selected level, and the commands that change the list as a whole. The real services of Core work on a project that was generated in a temporary folder; the recycle bin, the
/// level editor and the dialogs are fakes.
/// </summary>
[TestClass]
public class LevelListViewModelTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Page)> OpenAsync(string engineId = EngineIds.Trle)
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", engineId);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		return (session, page);
	}

	private static string[] Names(LevelListViewModel list)
		=> [.. list.Items.Select(static row => row.Name)];

	private static string[] FileOrder(ProjectSessionViewModel session)
		=> [.. session.Session.Project.Document.Levels.Select(static level => level.Name)];

	[TestMethod]
	public async Task TheListShowsTheLevelsOfTheProjectInTheOrderOfItsFile()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault" }, Names(page.List));
		Assert.IsFalse(page.List.IsEmpty);
		Assert.AreEqual("TombIDE.Shell.Modes.Levels.Context(3)", page.Context);

		// A level shows the file that it opens: the one that it names, or else the latest one. An external level has the prefix and the full path.
		Assert.AreEqual("~/Moss Garden.prj2", page.List.Items[0].FileText);
		Assert.AreEqual("~/Salt Cellar.prj2", page.List.Items[1].FileText);
		Assert.IsTrue(page.List.Items[2].DisplayName.StartsWith("TombIDE.Shell.LevelManager.ExternalPrefix", StringComparison.Ordinal));
		Assert.IsTrue(page.List.Items[2].DisplayName.EndsWith("Harbor Vault", StringComparison.Ordinal));
		Assert.IsTrue(Path.IsPathRooted(page.List.Items[2].FileText));
		Assert.IsTrue(page.List.Items[2].FileText.EndsWith("Harbor Vault.prj2", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task ALevelWhoseFolderIsGoneStaysInTheListAndIsMarked()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		Directory.Delete(page.List.Items[1].Level.Directory, recursive: true);

		await page.List.ReloadAsync();

		Assert.AreEqual(3, page.List.Items.Count, "A level that cannot be used is not dropped from the list or from the project file.");
		Assert.IsTrue(page.List.Items[1].HasProblem);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Health.FolderMissing", page.List.Items[1].ProblemText);
		Assert.AreEqual(3, FileOrder(session).Length);
	}

	[TestMethod]
	public async Task ALevelThatTheScanRepairsIsToldOnce()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string prj2 = Prj2Fixtures.Write(Path.Combine(session.Session.Project.LevelsDirectory, "Fresh Cave", "Fresh Cave.prj2"));

		Prj2Fixtures.AddGhostBlockOfAnOlderVersion(prj2);

		await page.List.ReloadAsync(scan: true);
		await page.List.ReloadAsync(scan: true);

		StringAssert.StartsWith(_parts.Prompts.Information.Single(), "Fresh Cave.prj2:");
		StringAssert.Contains(_parts.Prompts.Information[0], "[2, 3]");
	}

	// On one thread, as in the program: the write of the scan starts a read of its own, and what one read tells is gone before another one looks.
	[TestMethod]
	public void ANewLevelWithoutTheGameSettingsOfTheProjectIsToldOnce()
		=> PumpThread.Run(TellNewLevelsAsync);

	private static async Task TellNewLevelsAsync(PumpThread ui)
	{
		// Says of every new level what the scan says of one behind a link that is set for another game. A link cannot be made everywhere.
		using var parts = new ShellParts(static self => [new LevelManagerPageFactory(self.LevelServices with { Scanner = new ChangingScanner(self.LevelServices.Scanner, static result => result with { KeptSettings = result.AddedLevels }) })], dispatcher: ui);
		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple");
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;
		Assert.AreEqual(0, parts.Prompts.Information.Count);

		_ = Prj2Fixtures.Write(Path.Combine(session.Session.Project.LevelsDirectory, "Fresh Cave", "Fresh Cave.prj2"));

		await page.List.ReloadAsync(scan: true);
		await page.List.ReloadAsync(scan: true);

		string fresh = parts.Prompts.Information.Single();

		StringAssert.StartsWith(fresh, "TombIDE.Shell.LevelManager.Scan.KeptSettings(Fresh Cave)");
		StringAssert.EndsWith(fresh, "TombIDE.Shell.LevelManager.Scan.CheckSettings");

		// A file that could not be set is in the same box, with its reason.
		string readOnly = Prj2Fixtures.Write(Path.Combine(session.Session.Project.LevelsDirectory, "Old Cave", "Main.prj2"));

		File.SetAttributes(readOnly, FileAttributes.ReadOnly);

		try
		{
			await page.List.ReloadAsync(scan: true);
			await page.List.ReloadAsync(scan: true);
		}
		finally
		{
			File.SetAttributes(readOnly, FileAttributes.Normal);
		}

		Assert.AreEqual(2, parts.Prompts.Information.Count);
		StringAssert.Contains(parts.Prompts.Information[1], "KeptSettings(Old Cave)");
		StringAssert.Contains(parts.Prompts.Information[1], "TombIDE.Shell.LevelManager.Scan.SettingsFailedOne(1|" + Path.Combine("Old Cave", "Main.prj2") + ": The file Main.prj2 is read-only.)");
	}

	[TestMethod]
	[DataRow(2, 0)]
	[DataRow(10, 0)]
	[DataRow(12, 2)]
	public void OfManyFilesThatCouldNotBeSetTenAreNamedAndTheRestIsCounted(int files, int unnamed)
		=> PumpThread.Run(async ui =>
		{
			bool isTold = false;

			using var parts = new ShellParts(self => [new LevelManagerPageFactory(self.LevelServices with { Scanner = new ChangingScanner(self.LevelServices.Scanner, result =>
			{
				if (isTold)
					return result;

				isTold = true;

				return result with { Failures = [.. Enumerable.Range(1, files).Select(number => new Prj2UpdateFailure(Path.Combine(result.Project.LevelsDirectory, number + ".prj2"), "Reason."))] };
			}) })], dispatcher: ui);

			ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple");

			await ((LevelManagerPageViewModel)session.CurrentPage!).Loaded;

			string[] lines = parts.Prompts.Information.Single().Split(Environment.NewLine);

			Assert.AreEqual("TombIDE.Shell.LevelManager.Scan.SettingsFailed(" + files + "|1.prj2: Reason.", lines[0]);
			Assert.AreEqual(Math.Min(files, 10), lines.Count(static line => line.Contains(".prj2: Reason.", StringComparison.Ordinal)));
			CollectionAssert.AreEqual(
				unnamed == 0 ? Array.Empty<string>() : ["TombIDE.Shell.LevelManager.Scan.SettingsFailedMore(" + unnamed + "))"],
				lines.Where(static line => line.Contains("SettingsFailedMore", StringComparison.Ordinal)).ToArray());
		});

	private sealed class ChangingScanner(ILevelFolderScanner inner, Func<LevelScanResult, LevelScanResult> change) : ILevelFolderScanner
	{
		public Task<LevelScanResult> ScanAsync(Project project, bool updateGameSettings = true, IProgress<LevelScanProgress>? progress = null, CancellationToken cancellationToken = default)
			=> ScanAsync(() => project, updateGameSettings, progress, cancellationToken);

		public async Task<LevelScanResult> ScanAsync(Func<Project> currentProject, bool updateGameSettings = true, IProgress<LevelScanProgress>? progress = null, CancellationToken cancellationToken = default)
			=> change(await inner.ScanAsync(currentProject, updateGameSettings, progress, cancellationToken));
	}

	[TestMethod]
	public async Task TheSearchNarrowsTheListAndSwitchesTheReorderOff()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;

		list.SelectedRow = list.Items[1];

		Assert.IsTrue(list.CanReorder);
		Assert.IsTrue(list.MoveUpCommand.CanExecute(null));

		list.SearchText = "moss";

		CollectionAssert.AreEqual(new[] { "Moss Garden" }, Names(list));
		Assert.IsTrue(list.IsFiltered);
		Assert.IsFalse(list.CanReorder);
		Assert.AreEqual("TombIDE.Shell.LevelManager.SearchCount(1|3)", list.SearchCountText);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Hint.Filtered", list.ReorderHint);
		Assert.IsFalse(list.MoveUpCommand.CanExecute(null), "The order cannot be changed while a search narrows the list.");
		Assert.IsFalse(list.MoveDownCommand.CanExecute(null));

		list.SearchText = "nothing like it";

		Assert.IsTrue(list.HasNoMatches);

		list.ClearSearchCommand.Execute(null);

		Assert.AreEqual(3, list.Items.Count);
		Assert.IsTrue(list.CanReorder);
		Assert.AreEqual(string.Empty, list.SearchCountText);
	}

	[TestMethod]
	public async Task MovingALevelDownWritesTheOrderAndKeepsTheSameRowSelected()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;
		LevelRowViewModel moss = list.Items[0];

		list.SelectedRow = moss;

		await list.MoveDownCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Moss Garden", "Harbor Vault" }, Names(list));
		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Moss Garden", "Harbor Vault" }, FileOrder(session));
		Assert.AreSame(moss, list.SelectedRow, "The row is the same object, so that a list box keeps the focus on it.");
		Assert.AreSame(moss, list.Items[1]);

		await list.MoveUpCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault" }, FileOrder(session));
	}

	[TestMethod]
	public async Task TheFirstLevelCannotMoveUpAndTheLastCannotMoveDown()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;

		list.SelectedRow = list.Items[0];

		Assert.IsFalse(list.MoveUpCommand.CanExecute(null));
		Assert.IsTrue(list.MoveDownCommand.CanExecute(null));

		list.SelectedRow = list.Items[2];

		Assert.IsTrue(list.MoveUpCommand.CanExecute(null));
		Assert.IsFalse(list.MoveDownCommand.CanExecute(null));

		list.SelectedRow = null;

		Assert.IsFalse(list.MoveUpCommand.CanExecute(null));
		Assert.IsFalse(list.OpenInEditorCommand.CanExecute(null));
		Assert.IsFalse(list.DeleteCommand.CanExecute(null));
	}

	[TestMethod]
	[DataRow(0, 3, "Salt Cellar,Harbor Vault,Moss Garden", DisplayName = "dropped below the last level")]
	[DataRow(0, 2, "Salt Cellar,Moss Garden,Harbor Vault", DisplayName = "dropped between two levels, below its own place")]
	[DataRow(0, 1, "Moss Garden,Salt Cellar,Harbor Vault", DisplayName = "dropped right below itself changes nothing")]
	[DataRow(0, 0, "Moss Garden,Salt Cellar,Harbor Vault", DisplayName = "dropped right above itself changes nothing")]
	[DataRow(2, 0, "Harbor Vault,Moss Garden,Salt Cellar", DisplayName = "dropped above the first level")]
	public async Task ADropMovesTheLevelToTheInsertionPlace(int from, int insertionIndex, string expected)
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		await page.List.MoveRowAsync(page.List.Items[from], insertionIndex);

		CollectionAssert.AreEqual(expected.Split(','), FileOrder(session));
		CollectionAssert.AreEqual(expected.Split(','), Names(page.List));
	}

	[TestMethod]
	public async Task ADropWhileTheSearchIsActiveChangesNothing()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SearchText = "e";

		await page.List.MoveRowAsync(page.List.Items[0], 3);

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault" }, FileOrder(session));
	}

	[TestMethod]
	public async Task DeletingAnInternalLevelAsksAndSendsItsFolderToTheRecycleBin()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;
		string folder = list.Items[1].Level.Directory;

		list.SelectedRow = list.Items[1];

		await list.DeleteCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "TombIDE.Shell.LevelManager.Delete.Folder(Salt Cellar)" }, _parts.Prompts.Confirmations);
		CollectionAssert.AreEqual(new[] { folder }, _parts.Recycler.Recycled);
		CollectionAssert.AreEqual(new[] { "Moss Garden", "Harbor Vault" }, FileOrder(session));
		CollectionAssert.AreEqual(new[] { "Moss Garden", "Harbor Vault" }, Names(list));
		Assert.IsNotNull(list.SelectedRow, "The level after the removed one is selected.");
		Assert.AreEqual("Harbor Vault", list.SelectedRow.Name);
	}

	[TestMethod]
	public async Task AnExternalLevelOnlyLeavesTheListAndItsFolderIsNeverTouched()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;
		string folder = list.Items[2].Level.Directory;

		list.SelectedRow = list.Items[2];

		await list.DeleteCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "TombIDE.Shell.LevelManager.Delete.List(Harbor Vault)" }, _parts.Prompts.Confirmations);
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);
		Assert.IsTrue(Directory.Exists(folder));
		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar" }, FileOrder(session));
	}

	[TestMethod]
	public async Task ALevelWhoseFolderAnotherLevelIsInToo_OnlyLeavesTheList_AndTheQuestionSaysWhy()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;
		string folder = list.Items[0].Level.Directory;
		string inside = Path.Combine(folder, "Inside");

		_ = Directory.CreateDirectory(inside);
		File.Copy(LevelFiles.ResolveMain(list.Items[0].Level)!, Path.Combine(inside, "Pepper.prj2"));
		_ = await session.Session.UpdateDocumentAsync(static document => document with { Levels = [.. document.Levels, new LevelEntry("Pepper", "Levels/Moss Garden/Inside", null)] });
		list.SelectedRow = list.Items[0];

		await list.DeleteCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "TombIDE.Shell.LevelManager.Delete.Shared(Moss Garden|Pepper) TombIDE.Shell.LevelManager.Delete.ComesBack" }, _parts.Prompts.Confirmations);
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);
		Assert.IsTrue(File.Exists(Path.Combine(inside, "Pepper.prj2")));
		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Harbor Vault", "Pepper" }, FileOrder(session));
	}

	[TestMethod]
	public async Task TwoLevelsInOneFolderAreTwoRows_AndADeleteTakesTheOneThatIsSelected()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;
		LevelRowViewModel moss = list.Items[0];

		list.SelectedRow = moss;

		await AddToTheFolderOfTheFirstAsync(session, "Pepper");
		await list.ReloadAsync();
		await list.ReloadAsync();

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault", "Pepper" }, Names(list));
		Assert.AreSame(moss, list.Items[0]);
		Assert.AreSame(moss, list.SelectedRow);

		LevelRowViewModel pepper = list.Items[3];

		list.SelectedRow = pepper;

		await list.MoveUpCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Pepper", "Harbor Vault" }, FileOrder(session));
		Assert.AreSame(pepper, list.SelectedRow);

		await list.DeleteCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault" }, Names(list));
		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault" }, FileOrder(session));
		CollectionAssert.AreEqual(new[] { "TombIDE.Shell.LevelManager.Delete.Shared(Pepper|Moss Garden)" }, _parts.Prompts.Confirmations);
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);
		Assert.AreEqual(0, _parts.Prompts.Errors.Count);
	}

	[TestMethod]
	public async Task ARowOfALevelThatLeftTheListDoesNotDeleteTheOtherLevelOfItsFolder()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;

		await AddToTheFolderOfTheFirstAsync(session, "Pepper");
		await list.ReloadAsync();

		list.SelectedRow = list.Items[3];

		// The level leaves the list while the question is there.
		_parts.Prompts.WhenAsked = () => session.Session.UpdateDocumentAsync(static document => document with { Levels = [.. document.Levels.Take(3)] }).GetAwaiter().GetResult();

		await list.DeleteCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault" }, FileOrder(session));
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.Contains(_parts.Prompts.Errors[0], "NotListed");
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);
	}

	[TestMethod]
	public async Task ALevelThatGotAnotherNameKeepsItsRow_AlsoBesideAnotherLevelOfItsFolder()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;

		await AddToTheFolderOfTheFirstAsync(session, "Pepper");
		await list.ReloadAsync();

		LevelRowViewModel moss = list.Items[0];
		LevelRowViewModel pepper = list.Items[3];

		list.SelectedRow = moss;
		_ = await session.Session.UpdateDocumentAsync(static document => document with { Levels = [document.Levels[3], document.Levels[1], document.Levels[2], document.Levels[0] with { Name = "Fern Garden" }] });
		await list.ReloadAsync();

		CollectionAssert.AreEqual(new[] { "Pepper", "Salt Cellar", "Harbor Vault", "Fern Garden" }, Names(list));
		Assert.AreSame(pepper, list.Items[0]);
		Assert.AreSame(moss, list.Items[3]);
		Assert.AreSame(moss, list.SelectedRow);
	}

	private static async Task AddToTheFolderOfTheFirstAsync(ProjectSessionViewModel session, string name)
		=> _ = await session.Session.UpdateDocumentAsync(document => document with { Levels = [.. document.Levels, new LevelEntry(name, document.Levels[0].Folder, null)] });

	[TestMethod]
	public async Task ADeclinedDeleteChangesNothing()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Prompts.ConfirmAnswer = false;
		page.List.SelectedRow = page.List.Items[0];

		await page.List.DeleteCommand.ExecuteAsync(null);

		Assert.AreEqual(1, _parts.Prompts.Confirmations.Count);
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);
		Assert.AreEqual(3, FileOrder(session).Length);
	}

	[TestMethod]
	public async Task AFolderThatCannotGoIntoTheRecycleBinKeepsTheLevelInTheListAndSaysWhy()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Recycler.Fail = true;
		page.List.SelectedRow = page.List.Items[0];

		await page.List.DeleteCommand.ExecuteAsync(null);

		Assert.AreEqual(3, FileOrder(session).Length);
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.StartsWith(_parts.Prompts.Errors[0], "TombIDE.Shell.LevelManager.Error.FolderLocked");
	}

	[TestMethod]
	public async Task OpenInEditorStartsTheLevelEditorWithTheFileThatTheLevelOpens()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = page.List.Items[0];

		page.List.OpenInEditorCommand.Execute(null);

		(string program, string[] arguments, string? directory) = _parts.Starter.Programs.Single();

		Assert.AreEqual("TombEditor.exe", Path.GetFileName(program));
		CollectionAssert.AreEqual(new[] { Path.Combine(page.List.Items[0].Level.Directory, "Moss Garden.prj2") }, arguments);
		Assert.AreEqual(Path.GetDirectoryName(program), directory);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.LevelManager.Open.Status");
	}

	[TestMethod]
	public async Task ALevelThatCannotBeUsedIsNotOpenedAndTheUserIsTold()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		Directory.Delete(page.List.Items[0].Level.Directory, recursive: true);

		await page.List.ReloadAsync();

		page.List.SelectedRow = page.List.Items[0];
		page.List.OpenInEditorCommand.Execute(null);

		Assert.AreEqual(0, _parts.Starter.Programs.Count);
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.StartsWith(_parts.Prompts.Errors[0], "TombIDE.Shell.LevelManager.Open.Invalid");
	}

	[TestMethod]
	public async Task OpenLevelFolderShowsTheFolderOfTheSelectedLevel()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = page.List.Items[1];
		page.List.OpenFolderCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { page.List.Items[1].Level.Directory }, _parts.Starter.Folders);
	}

	[TestMethod]
	public async Task RefreshAddsALevelFolderThatTheProjectDoesNotListAndSaysSo()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string folder = Path.Combine(session.Session.Project.LevelsDirectory, "Fresh Cave");

		_ = Directory.CreateDirectory(folder);
		TombIDE.Core.Tests.Support.Prj2Fixtures.Write(Path.Combine(folder, "Fresh Cave.prj2"));

		await page.List.RefreshCommand.ExecuteAsync(null);

		Assert.AreEqual(4, page.List.Items.Count, _parts.StatusBar.Message);
		Assert.AreEqual("Fresh Cave", page.List.Items[3].Name);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.LevelManager.Scan.AddedOne");
	}

	[TestMethod]
	public async Task RenameAndRebuildRunTheHooksThatTheTestSetsInsteadOfThoseOfThePage()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();
		LevelListViewModel list = page.List;
		var renamed = new List<string>();
		var rebuilt = new List<string>();

		list.SelectedRow = list.Items[0];

		Assert.IsTrue(list.RenameCommand.CanExecute(null), "The page sets Rename Level.");
		Assert.IsTrue(list.RebuildCommand.CanExecute(null), "The page sets Re-build Level.");
		Assert.IsTrue(page.RebuildAllLevelsCommand.CanExecute(null));
		Assert.IsTrue(page.PublishCommand.CanExecute(null), "The page sets Publish.");

		list.RenameLevelAsync = row => Task.Run(() => renamed.Add(row.Name));
		list.RebuildLevelAsync = row => Task.Run(() => rebuilt.Add(row.Name));

		await list.RenameCommand.ExecuteAsync(null);
		await list.RebuildCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "Moss Garden" }, renamed);
		CollectionAssert.AreEqual(new[] { "Moss Garden" }, rebuilt);

		list.Items[0].SetBuildState(LevelBuildState.Running, 45);

		Assert.IsFalse(list.RebuildCommand.CanExecute(null), "Re-build Level is disabled for a level that is building or queued.");
		Assert.AreEqual("TombIDE.Shell.LevelManager.Build.Running(45)", list.Items[0].BuildText);

		list.Items[0].SetBuildState(LevelBuildState.Succeeded);

		Assert.IsTrue(list.RebuildCommand.CanExecute(null));
		Assert.AreEqual(string.Empty, list.Items[0].BuildText);
	}

	[TestMethod]
	public async Task AProjectWithNoLevelsShowsTheEmptyStateWithTwoTilesAndDisablesWhatNeedsLevels()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		foreach (LevelRowViewModel row in page.List.Items.ToArray())
		{
			page.List.SelectedRow = row;

			_parts.Prompts.ConfirmAnswer = true;
			await page.List.DeleteCommand.ExecuteAsync(null);
		}

		Assert.IsTrue(page.List.IsEmpty);
		Assert.IsFalse(page.List.HasLevels);
		Assert.AreEqual("TombIDE.Shell.Modes.Levels.Context(0)", page.Context);
		Assert.AreEqual(2, page.List.Tiles.Count);
		Assert.IsTrue(page.List.Tiles[0].Command.CanExecute(null), "Create and Import stay enabled with no levels.");
		Assert.IsTrue(page.List.Tiles[1].Command.CanExecute(null));
		Assert.IsFalse(page.RebuildAllLevelsCommand.CanExecute(null));
		Assert.IsFalse(page.PublishCommand.CanExecute(null));
	}
}
