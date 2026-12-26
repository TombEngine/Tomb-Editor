using TombIDE.Core.LevelManager;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The details pane of the Level Manager: the <c>.prj2</c> file that the selected level opens, chosen in a grid of its files (the choice is written at once),
/// the backups that are hidden until they are asked for, and the Resources tab with its groups, its missing files and the programs that open them.
/// </summary>
[TestClass]
public class LevelDetailsViewModelTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Page)> OpenAsync()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		return (session, page);
	}

	// The write of a choice runs behind the property that was set; the test waits for what it changes.
	private static async Task EventuallyAsync(Func<bool> condition)
	{
		DateTime end = DateTime.UtcNow.AddSeconds(10);

		while (!condition() && DateTime.UtcNow < end)
			await Task.Delay(20);

		Assert.IsTrue(condition(), "The condition did not hold in 10 seconds.");
	}

	private static string? StartupFileOf(ProjectSessionViewModel session, string levelName)
		=> session.Session.Project.Document.Levels.Single(level => level.Name == levelName).StartupFile;

	[TestMethod]
	public async Task NothingSelectedShowsTheEmptyPane()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		Assert.IsFalse(page.Details.HasSelection);
		Assert.IsTrue(page.Details.HasNoSelection);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Details.HeaderNone", page.Details.HeaderText);
		Assert.AreEqual(0, page.Details.Files.Count);
	}

	[TestMethod]
	public async Task ALevelThatNamesItsFileShowsTheChoiceAndALevelThatDoesNotFollowsTheLatestFile()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = page.List.Items[0];

		Assert.AreEqual("TombIDE.Shell.LevelManager.Details.Header(Moss Garden)", page.Details.HeaderText);
		Assert.IsFalse(page.Details.UseLatestFile);
		Assert.IsTrue(page.Details.UseSpecificFile);
		Assert.IsTrue(page.Details.CanChooseFile);
		Assert.AreEqual("Moss Garden.prj2", page.Details.SelectedFile?.Name);

		page.List.SelectedRow = page.List.Items[1];

		Assert.IsTrue(page.Details.UseLatestFile);
		Assert.IsFalse(page.Details.CanChooseFile, "The grid waits while the level follows the latest file.");
		Assert.IsNull(page.Details.SelectedFile);
		CollectionAssert.AreEqual(new[] { "Salt Cellar.prj2" }, page.Details.Files.Select(static file => file.Name).ToArray());
		Assert.AreEqual("TombIDE.Shell.LevelManager.Details.Opens(Salt Cellar.prj2)", page.Details.OpensText);
	}

	[TestMethod]
	public async Task ChoosingTheLatestFileWritesItAndTheGridWaits()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = page.List.Items[0];

		Assert.AreEqual("Moss Garden.prj2", StartupFileOf(session, "Moss Garden"));

		page.Details.UseLatestFile = true;

		Assert.IsNull(page.Details.SelectedFile, "The grid has no choice while the level follows the latest file.");
		Assert.IsFalse(page.Details.CanChooseFile);

		await EventuallyAsync(() => StartupFileOf(session, "Moss Garden") is null);
	}

	[TestMethod]
	public async Task SwitchingToASpecificFileKeepsTheFileThatTheLevelOpensNow()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string folder = page.List.Items[1].Level.Directory;

		// Salt Cellar follows the latest file, and the latest one is the night file.
		File.WriteAllText(Path.Combine(folder, "Salt Cellar night.prj2"), "level project");
		File.SetLastWriteTimeUtc(Path.Combine(folder, "Salt Cellar night.prj2"), DateTime.UtcNow.AddDays(1));

		page.List.SelectedRow = page.List.Items[1];

		Assert.IsTrue(page.Details.UseLatestFile);
		Assert.AreEqual(2, page.Details.Files.Count);

		page.Details.UseSpecificFile = true;

		await EventuallyAsync(() => StartupFileOf(session, "Salt Cellar") == "Salt Cellar night.prj2");
	}

	[TestMethod]
	public async Task ChoosingAFileWritesItsNameAndTheLevelFile()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string folder = page.List.Items[0].Level.Directory;

		File.WriteAllText(Path.Combine(folder, "Moss Garden night.prj2"), "level project");

		page.List.SelectedRow = page.List.Items[0];

		await page.Details.ChooseFileAsync("Moss Garden night.prj2");

		Assert.AreEqual("Moss Garden night.prj2", StartupFileOf(session, "Moss Garden"));
		Assert.AreEqual("Moss Garden night.prj2", page.Details.SelectedFile?.Name, "The grid shows the choice after the list was read again.");
		Assert.AreEqual("Moss Garden", page.List.SelectedRow?.Name, "The level stays selected after the choice is written.");
		Assert.IsTrue(File.ReadAllText(Path.Combine(folder, "project.trlvl")).Contains("Moss Garden night.prj2", StringComparison.Ordinal), "The level file has the choice as well, for the releases that read it.");

		await page.Details.ChooseFileAsync(null);

		Assert.IsNull(StartupFileOf(session, "Moss Garden"));
		Assert.IsTrue(page.Details.UseLatestFile);
	}

	[TestMethod]
	public async Task AChoiceThatCannotBeWrittenIsReportedAndTheGridShowsWhatTheProjectHolds()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = page.List.Items[0];

		await page.Details.ChooseFileAsync("not there.prj2");

		Assert.AreEqual("Moss Garden.prj2", StartupFileOf(session, "Moss Garden"));
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.StartsWith(_parts.Prompts.Errors[0], "TombIDE.Shell.LevelManager.Error.FileNotInLevel");
	}

	[TestMethod]
	public async Task BackupsAreHiddenUntilTheyAreAskedForAndAStartupFileThatIsABackupShowsThem()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string folder = page.List.Items[1].Level.Directory;

		File.WriteAllText(Path.Combine(folder, "Salt Cellar.backup.prj2"), "level project");

		page.List.SelectedRow = page.List.Items[1];

		CollectionAssert.AreEqual(new[] { "Salt Cellar.prj2" }, page.Details.Files.Select(static file => file.Name).ToArray());

		page.Details.ShowAllFiles = true;

		Prj2FileRowViewModel backup = page.Details.Files.Single(static file => file.IsBackup);

		Assert.AreEqual("Salt Cellar.backup.prj2", backup.Name);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Details.Backup", backup.BackupText);

		page.Details.ShowAllFiles = false;

		Assert.AreEqual(1, page.Details.Files.Count);

		// A level that opens a backup shows its files with the backups, so that the choice is visible in the grid.
		_ = await _parts.LevelServices.Levels.SetMainFileAsync(() => session.Session.Project, page.List.Items[1].Level, "Salt Cellar.backup.prj2");

		await page.List.ReloadAsync();

		page.List.SelectedRow = page.List.Items[1];

		Assert.IsTrue(page.Details.ShowAllFiles);
		Assert.AreEqual("Salt Cellar.backup.prj2", page.Details.SelectedFile?.Name);
	}

	// A level whose main file names a texture that is there, a texture that is gone, and the wad of the level editor.
	private static void WriteLevelWithResources(string folder, string name)
	{
		string prj2 = Path.Combine(folder, name + ".prj2");
		string texture = Path.Combine(folder, "wall.png");
		string missing = Path.Combine(folder, "gone.png");

		File.Copy(Path.Combine(RepositoryResources.AssetsDirectory, "Textures", "default.png"), texture, overwrite: true);
		File.Copy(texture, missing, overwrite: true);

		Level level = Level.CreateSimpleLevel();

		level.Settings.LevelFilePath = prj2;
		level.Settings.Textures.Add(new LevelTexture(level.Settings, texture));
		level.Settings.Textures.Add(new LevelTexture(level.Settings, missing));
		_ = level.Settings.LoadWad(Path.Combine(RepositoryResources.AssetsDirectory, "Wads", "TombEngine.wad2"));

		Prj2Writer.SaveToPrj2(prj2, level);
		File.Delete(missing);
	}

	[TestMethod]
	public async Task TheResourcesAreReadWhenTheTabIsShownAndAMissingFileIsMarked()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		WriteLevelWithResources(page.List.Items[0].Level.Directory, "Moss Garden");

		page.List.SelectedRow = page.List.Items[0];

		Assert.AreEqual(0, page.Details.ResourceGroups.Count, "The resources are not read while the tab is not shown.");

		page.Details.IsResourcesTab = true;

		await EventuallyAsync(() => page.Details.ResourceGroups.Count == 3);

		Assert.IsFalse(page.Details.IsLoadingResources);
		Assert.IsTrue(page.Details.HasResources);

		LevelResourceGroupViewModel textures = page.Details.ResourceGroups[0];
		LevelResourceGroupViewModel wads = page.Details.ResourceGroups[1];
		LevelResourceGroupViewModel geometry = page.Details.ResourceGroups[2];

		Assert.AreEqual("TombIDE.Shell.LevelManager.Resources.Textures", textures.Title);
		Assert.AreEqual(2, textures.Count);
		Assert.AreEqual(1, wads.Count);
		Assert.AreEqual(0, geometry.Count);

		LevelResourceViewModel wall = textures.Items.Single(static resource => resource.Name == "wall.png");
		LevelResourceViewModel gone = textures.Items.Single(static resource => resource.Name == "gone.png");

		Assert.IsFalse(wall.IsMissing);
		Assert.IsTrue(gone.IsMissing);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Resources.NotFound", gone.FolderText);
		Assert.AreEqual(LevelResourceKind.Wad, wads.Items[0].Kind);
	}

	[TestMethod]
	public async Task AWadOpensInTheWadToolOtherFilesInTheirOwnProgramAndAMissingFileDoesNotOpen()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		WriteLevelWithResources(page.List.Items[0].Level.Directory, "Moss Garden");

		page.List.SelectedRow = page.List.Items[0];
		page.Details.IsResourcesTab = true;

		await EventuallyAsync(() => page.Details.ResourceGroups.Count == 3);

		LevelResourceViewModel wad = page.Details.ResourceGroups[1].Items[0];
		LevelResourceViewModel wall = page.Details.ResourceGroups[0].Items.Single(static resource => resource.Name == "wall.png");
		LevelResourceViewModel gone = page.Details.ResourceGroups[0].Items.Single(static resource => resource.Name == "gone.png");

		page.Details.OpenResourceCommand.Execute(wad);
		page.Details.OpenResourceCommand.Execute(wall);

		Assert.IsFalse(page.Details.OpenResourceCommand.CanExecute(gone));
		Assert.AreEqual("WadTool.exe", Path.GetFileName(_parts.Starter.Programs[0].FileName));
		CollectionAssert.AreEqual(new[] { wad.Path }, _parts.Starter.Programs[0].Arguments);
		Assert.AreEqual(wall.Path, _parts.Starter.Programs[1].FileName, "A texture is started through the shell, which opens it with the program of the user.");

		page.Details.OpenContainingFolderCommand.Execute(wall);

		CollectionAssert.AreEqual(new[] { wall.Path }, _parts.Starter.Revealed);

		page.Details.OpenWithCommand.Execute(wall);

		Assert.AreEqual("rundll32.exe", _parts.Starter.Programs[2].FileName);
		Assert.AreEqual(wall.Path, _parts.Starter.Programs[2].Arguments[1]);
	}

	[TestMethod]
	public async Task AResourceOpensWithTheProgramsOfTheSidebar_WithoutTheOnesThatOpenNoResources()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();
		string folder = Path.Combine(_parts.Workspace.Root, "programs");
		string painter = Path.Combine(folder, "Painter.exe");

		_ = Directory.CreateDirectory(folder);
		await File.WriteAllTextAsync(painter, "no real program");
		await page.Details.LoadResourceProgramsAsync();

		Assert.AreEqual(0, page.Details.ResourcePrograms.Count, "The sidebar starts with the tools of the suite, which open no resources.");

		_ = await _parts.Settings.UpdateAsync(current => current with { SidebarShortcuts = [Path.Combine(folder, "tombeditor.exe"), painter, Path.Combine(folder, "build.bat"), Path.Combine(folder, "NG_Center.exe")] });
		await page.Details.LoadResourceProgramsAsync();

		ResourceProgramViewModel program = page.Details.ResourcePrograms.Single();
		var texture = new LevelResourceViewModel(Path.Combine(folder, "wall.png"), LevelResourceKind.Texture, exists: true, string.Empty);

		Assert.AreEqual(painter, program.Path);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Resources.OpenWithProgram(Painter)", program.Header);

		program.OpenCommand.Execute(texture);

		Assert.AreEqual(painter, _parts.Starter.Programs.Single().FileName);
		CollectionAssert.AreEqual(new[] { texture.Path }, _parts.Starter.Programs[0].Arguments);
		Assert.IsFalse(program.OpenCommand.CanExecute(new LevelResourceViewModel(texture.Path, LevelResourceKind.Texture, exists: false, string.Empty)), "A file that is gone does not open.");
	}

	[TestMethod]
	public async Task ALevelWithoutResourcesSaysSo()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = page.List.Items[1];
		page.Details.IsResourcesTab = true;

		await EventuallyAsync(() => !page.Details.IsLoadingResources);

		Assert.IsFalse(page.Details.HasResources);
		Assert.IsTrue(page.Details.HasNoResources);
	}
}
