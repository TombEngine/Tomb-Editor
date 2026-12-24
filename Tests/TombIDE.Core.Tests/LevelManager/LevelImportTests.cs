using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// Importing a level: copying the named file, copying the selected files, keeping the folder in place, the progress of the copy, the refusals, and the cleanup of
/// a copy that does not finish.
/// </summary>
[TestClass]
public class LevelImportTests
{
	private readonly LevelImporter _importer = new();

	private FixtureWorkspace _workspace = null!;

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private (FixtureProject Fixture, Project Project) CreateProject(string engineId = EngineIds.Trle)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId);
		Project project = Documents.ProjectOf(fixture);

		new ProjectFileWriter().WriteAsync(project.FilePath, project.Document).GetAwaiter().GetResult();

		return (fixture, project);
	}

	// A level that was made elsewhere: a folder with three files, one of them a backup of the level editor.
	private string CreateExternalLevel(string folderName = "Foreign")
	{
		string folder = Path.GetFullPath(_workspace.PathOf("incoming/" + folderName));

		_ = Prj2Fixtures.Write(Path.Combine(folder, "Main.prj2"));
		_ = Prj2Fixtures.Write(Path.Combine(folder, "Alternative.prj2"));
		_ = Prj2Fixtures.Write(Path.Combine(folder, "Main 2024-05-06 10-30.backup.prj2"));
		FixtureProjects.WriteText(folder, "notes.txt", "notes");

		return folder;
	}

	private static ImportLevelRequest Request(string folder, LevelImportMode mode, string file = "Main.prj2")
		=> new() { Name = "Foreign Cave", DataFileName = "foreign", SourcePrj2File = Path.Combine(folder, file), Mode = mode };

	private static async Task<LevelOperationException> ExpectAsync(Task<LevelImportResult> import, LevelProblem problem)
	{
		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => import);

		Assert.AreEqual(problem, exception.Problem, exception.Message);

		return exception;
	}

	[TestMethod]
	public async Task CopyingTheNamedFileMakesALevelFolderWithThatFileOnly()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string source = CreateExternalLevel();

		LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile));

		Assert.AreEqual("Levels/Foreign Cave", fixture.Relative(result.Level.Directory));
		Assert.AreEqual("Main.prj2", result.Level.StartupFile);
		Assert.IsFalse(result.Level.IsExternal);
		CollectionAssert.AreEquivalent(new[] { "Main.prj2", "project.trlvl" }, Directory.GetFiles(result.Level.Directory).Select(Path.GetFileName).ToArray());
		Assert.AreEqual(new LevelEntry("Foreign Cave", "Levels/Foreign Cave", "Main.prj2"), result.Project.Document.Levels[^1]);
		Assert.IsTrue(File.Exists(Path.Combine(source, "Main.prj2")), "The original stays");
		StringAssert.Contains(File.ReadAllText(Path.Combine(result.Level.Directory, "project.trlvl")), "<StartupFile>Main.prj2</StartupFile>");
		Assert.AreEqual(result.Project.Document, new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document);
	}

	[TestMethod]
	public async Task TheCopiedFileGetsTheGameSettingsAndTheDataFileNameAndTheOriginalDoesNot()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string source = CreateExternalLevel();
		string before = Prj2Fixtures.Describe(Path.Combine(source, "Main.prj2"), fixture).GameExecutable;

		LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile));

		LevelSettings copied = Prj2Fixtures.ReadSettings(Path.Combine(result.Level.Directory, "Main.prj2"));

		Assert.AreEqual("Engine/tomb4.exe", Prj2Fixtures.Describe(Path.Combine(result.Level.Directory, "Main.prj2"), fixture).GameExecutable);
		Assert.AreEqual("TR4", copied.GameVersion.ToString());
		Assert.AreEqual("Engine/data/foreign.tr4", fixture.Relative(copied.MakeAbsolute(copied.GameLevelFilePath)));
		Assert.AreEqual(before, Prj2Fixtures.Describe(Path.Combine(source, "Main.prj2"), fixture).GameExecutable, "The original keeps its settings");
	}

	[TestMethod]
	public async Task TheCopiedFileStillFindsTheWadsAndTexturesOfTheOriginal()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();
		string wad = AddWad(source, "Main.prj2");

		LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile));

		Assert.AreEqual(0, result.Failures.Count);
		AssertFinds(wad, result);
		Assert.AreEqual(OwnWad, Prj2Fixtures.ReadSettingsOnly(Path.Combine(source, "Main.prj2")).Wads[0].Path, "The original keeps its paths.");
	}

	[TestMethod]
	public async Task AFileOverTheGameFolderIsStillFoundWhenTheLevelStaysInItsFolder()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();
		string wad = AddWad(source, "Main.prj2", Path.Combine(LevelSettings.VariableCreate(VariableType.GameDirectory), "own.wad2"));

		LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.KeepInPlace) with { UpdateGameSettings = true });

		Assert.AreEqual(0, result.Failures.Count);
		AssertFinds(wad, result);
	}

	[TestMethod]
	public async Task ALevelOfANewerVersionIsCopiedAsItIs_AndTheFilesThatItLostAreReported()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();
		string wad = AddWad(source, "Main.prj2");

		Prj2Fixtures.AddDataOfANewerVersion(Path.Combine(source, "Main.prj2"));

		LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile));

		CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(source, "Main.prj2")), File.ReadAllBytes(Path.Combine(result.Level.Directory, "Main.prj2")), "Nothing of the level is lost.");
		Assert.AreEqual(1, result.Failures.Count);
		StringAssert.Contains(result.Failures[0].Message, "newer version");
		StringAssert.Contains(result.Failures[0].Message, wad);
	}

	[TestMethod]
	public async Task ALevelThatIsRepairedInItsCopyIsReported()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();

		Prj2Fixtures.AddGhostBlockOfAnOlderVersion(Path.Combine(source, "Main.prj2"));

		LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile));

		Assert.AreEqual(Path.Combine(result.Level.Directory, "Main.prj2"), result.Repairs.Single().FilePath);
		StringAssert.Contains(result.Repairs[0].Message, "[2, 3]");
	}

	private static string OwnWad => Path.Combine(LevelSettings.VariableCreate(VariableType.LevelDirectory), "own.wad2");

	// Gives a level file a wad that lies beside it, or in its game folder when the path says so, which is the folder of the level then.
	private static string AddWad(string folder, string file, string? path = null)
	{
		string prj2 = Path.Combine(folder, file);
		string wad = Path.Combine(folder, "own.wad2");
		Level level = Level.CreateSimpleLevel();

		File.WriteAllText(wad, "a wad");
		level.Settings.LevelFilePath = prj2;
		level.Settings.GameDirectory = LevelSettings.VariableCreate(VariableType.LevelDirectory);
		level.Settings.Wads.Add(new ReferencedWad(level.Settings, path ?? OwnWad));
		Prj2Writer.SaveToPrj2(prj2, level);

		return wad;
	}

	private static void AssertFinds(string wad, LevelImportResult result)
	{
		LevelSettings settings = Prj2Fixtures.ReadSettingsOnly(Path.Combine(result.Level.Directory, "Main.prj2"));

		Assert.AreEqual(wad, settings.MakeAbsolute(settings.Wads[0].Path));
	}

	[TestMethod]
	public async Task CopyingTheSelectedFilesCopiesThemAndTheLevelOpensTheNamedOneWhenItIsAmongThem()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();

		ImportLevelRequest request = Request(source, LevelImportMode.CopySelectedFiles) with { SelectedFiles = [Path.Combine(source, "Main.prj2"), Path.Combine(source, "Alternative.prj2")] };
		LevelImportResult result = await _importer.ImportAsync(project, request);

		CollectionAssert.AreEquivalent(new[] { "Main.prj2", "Alternative.prj2", "project.trlvl" }, Directory.GetFiles(result.Level.Directory).Select(Path.GetFileName).ToArray());
		Assert.AreEqual("Main.prj2", result.Level.StartupFile);
		Assert.AreEqual(0, result.Failures.Count);
	}

	[TestMethod]
	public async Task TheLevelOpensTheLatestFileWhenTheNamedOneWasNotSelected()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();

		ImportLevelRequest request = Request(source, LevelImportMode.CopySelectedFiles) with { SelectedFiles = [Path.Combine(source, "Alternative.prj2")] };
		LevelImportResult result = await _importer.ImportAsync(project, request);

		Assert.IsNull(result.Level.StartupFile);
		Assert.IsFalse(File.Exists(Path.Combine(result.Level.Directory, "Main.prj2")));
	}

	[TestMethod]
	public async Task NothingSelectedIsRefusedBeforeAnythingIsCopied()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string source = CreateExternalLevel();

		_ = await ExpectAsync(_importer.ImportAsync(project, Request(source, LevelImportMode.CopySelectedFiles)), LevelProblem.NothingSelected);
		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels/Foreign Cave")));
	}

	[TestMethod]
	public async Task ASelectedFileThatIsABackupOrIsInAnotherFolderIsRefused()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();
		string other = CreateExternalLevel("Other");

		_ = await ExpectAsync(_importer.ImportAsync(project, Request(source, LevelImportMode.CopySelectedFiles) with { SelectedFiles = [Path.Combine(source, "Main 2024-05-06 10-30.backup.prj2")] }), LevelProblem.BackupFile);
		_ = await ExpectAsync(_importer.ImportAsync(project, Request(source, LevelImportMode.CopySelectedFiles) with { SelectedFiles = [Path.Combine(other, "Main.prj2")] }), LevelProblem.FileNotInLevel);
	}

	[TestMethod]
	public async Task KeepingTheFolderInPlaceListsAnExternalLevelAndTouchesNothingByDefault()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string source = CreateExternalLevel();
		string[] before = Scenarios.Snapshot(source);

		LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.KeepInPlace));

		Assert.AreEqual(source, result.Level.Directory);
		Assert.IsTrue(result.Level.IsExternal);
		Assert.AreEqual("Main.prj2", result.Level.StartupFile);
		Assert.AreEqual(source.Replace('\\', '/'), result.Project.Document.Levels[^1].Folder, "A folder outside of the project is stored as an absolute path");
		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels/Foreign Cave")));

		// Only the level file is added to the folder.
		string[] added = [.. Scenarios.Snapshot(source).Except(before).Select(static entry => entry.Split('|')[0])];

		CollectionAssert.AreEqual(new[] { "project.trlvl" }, added);
	}

	[TestMethod]
	public async Task KeepingTheFolderInPlaceCanSetTheGameSettingsOfEveryLevelFileThere()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string source = CreateExternalLevel();
		string backup = Path.Combine(source, "Main 2024-05-06 10-30.backup.prj2");
		string backupBefore = Prj2Fixtures.Describe(backup, fixture).GameExecutable;

		LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.KeepInPlace) with { UpdateGameSettings = true });

		Assert.AreEqual(0, result.Failures.Count);
		Assert.AreEqual("Engine/tomb4.exe", Prj2Fixtures.Describe(Path.Combine(source, "Main.prj2"), fixture).GameExecutable);
		Assert.AreEqual("Engine/tomb4.exe", Prj2Fixtures.Describe(Path.Combine(source, "Alternative.prj2"), fixture).GameExecutable);
		Assert.AreEqual(backupBefore, Prj2Fixtures.Describe(backup, fixture).GameExecutable, "A backup keeps what it has");
	}

	[TestMethod]
	public async Task AFolderThatTheProjectListsAlreadyCannotBeImportedInPlaceAgain()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();

		LevelImportResult first = await _importer.ImportAsync(project, Request(source, LevelImportMode.KeepInPlace));

		_ = await ExpectAsync(_importer.ImportAsync(first.Project, Request(source, LevelImportMode.KeepInPlace) with { Name = "Another Name" }), LevelProblem.AlreadyListed);
	}

	[TestMethod]
	public async Task ACopyReportsProgressForEveryFileCopiedAndUpdated()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();
		var reports = new List<LevelImportProgress>();
		ImportLevelRequest request = Request(source, LevelImportMode.CopySelectedFiles) with { SelectedFiles = [Path.Combine(source, "Main.prj2"), Path.Combine(source, "Alternative.prj2")] };

		_ = await _importer.ImportAsync(project, request, new ImmediateProgress<LevelImportProgress>(reports.Add));

		Assert.AreEqual(new LevelImportProgress(0, 4, null), reports[0]);
		Assert.AreEqual(4, reports[^1].Processed);
		Assert.AreEqual(5, reports.Count);
		CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, reports.Select(static report => report.Processed).ToArray());
	}

	[TestMethod]
	public async Task ACanceledCopyRemovesTheFolderThatItMade()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string source = CreateExternalLevel();
		using var cancellation = new CancellationTokenSource();
		var progress = new ImmediateProgress<LevelImportProgress>(report =>
		{
			if (report.Processed == 1)
				cancellation.Cancel();
		});
		ImportLevelRequest request = Request(source, LevelImportMode.CopySelectedFiles) with { SelectedFiles = [Path.Combine(source, "Main.prj2"), Path.Combine(source, "Alternative.prj2")] };

		await Cancellation.ExpectAsync(() => _importer.ImportAsync(project, request, progress, cancellation.Token));

		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels/Foreign Cave")));
		Assert.AreEqual(3, new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document.Levels.Count, "The project is unchanged");
		Assert.IsTrue(File.Exists(Path.Combine(source, "Main.prj2")), "The originals are untouched");
	}

	[TestMethod]
	public async Task ACanceledImportInPlaceDeletesNoFileOfTheLevel()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();
		using var cancellation = new CancellationTokenSource();

		cancellation.Cancel();

		await Cancellation.ExpectAsync(() => _importer.ImportAsync(project, Request(source, LevelImportMode.KeepInPlace) with { UpdateGameSettings = true }, cancellationToken: cancellation.Token));

		Assert.AreEqual(4, Directory.GetFiles(source).Length);
	}

	[TestMethod]
	public async Task AFileThatCannotBeReadIsReportedAndTheLevelIsImportedAnyway()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();

		File.WriteAllText(Path.Combine(source, "Alternative.prj2"), "not a level");

		ImportLevelRequest request = Request(source, LevelImportMode.CopySelectedFiles) with { SelectedFiles = [Path.Combine(source, "Main.prj2"), Path.Combine(source, "Alternative.prj2")] };
		LevelImportResult result = await _importer.ImportAsync(project, request);

		Assert.AreEqual(1, result.Failures.Count);
		StringAssert.EndsWith(result.Failures[0].FilePath, "Alternative.prj2");
		Assert.IsNotNull(result.Level);
	}

	[TestMethod]
	public async Task AFileInTheLevelsFolderOfTheProjectCannotBeImported()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		LevelOperationException exception = await ExpectAsync(_importer.ImportAsync(project, Request(fixture.Absolute("Levels/Moss Garden"), LevelImportMode.CopySpecifiedFile, "Moss Garden.prj2") with { Name = "Other" }), LevelProblem.AlreadyInLevelsFolder);

		Assert.AreEqual(fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2"), exception.Detail);
	}

	[TestMethod]
	[DataRow("Main 2024-05-06 10-30.backup.prj2", LevelProblem.BackupFile)]
	[DataRow("notes.txt", LevelProblem.NotAPrj2File)]
	[DataRow("Missing.prj2", LevelProblem.SourceMissing)]
	public async Task AFileThatIsABackupNotAPrj2FileOrNotThereCannotBeImported(string file, LevelProblem problem)
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();

		_ = await ExpectAsync(_importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile, file)), problem);
	}

	[TestMethod]
	public async Task ATargetFolderThatHasFilesIsRefusedAndLeftAlone()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string source = CreateExternalLevel();

		FixtureProjects.WriteText(fixture.Root, "Levels/Foreign Cave/mine.txt", "mine");

		_ = await ExpectAsync(_importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile)), LevelProblem.FolderNotEmpty);
		Assert.AreEqual("mine", File.ReadAllText(fixture.Absolute("Levels/Foreign Cave/mine.txt")));
	}

	[TestMethod]
	public async Task TheNamesFollowTheRulesOfNewLevels()
	{
		(_, Project project) = CreateProject();
		string source = CreateExternalLevel();

		LevelOperationException plain = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile) with { Name = "Caf" + (char)233 }));
		LevelOperationException used = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile) with { Name = "Moss Garden" }));

		Assert.AreEqual(LevelProblem.NameNotPlainText, plain.Problem);
		Assert.AreEqual(LevelProblem.NameInUse, used.Problem);
	}

	[TestMethod]
	public async Task TheScriptRegistrationIsReturnedWhenAskedFor()
	{
		(_, Project project) = CreateProject(EngineIds.Ten);
		string source = CreateExternalLevel();

		LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile) with { GenerateScript = true, AmbientSoundId = 110, EnableHorizon = true });

		Assert.AreEqual(new ScriptRegistration("Foreign Cave", "foreign", 110, true), result.Registration);
	}

	[TestMethod]
	public async Task EveryEngineGetsItsOwnSettingsInAnImportedLevel()
	{
		var setup = ExpectedResults.Load<Dictionary<string, LevelSetupExpectation>>("level-setup.json");

		foreach (string engineId in EngineIds.All)
		{
			using var workspace = new FixtureWorkspace();
			FixtureProject fixture = workspace.CreateProject(engineId, new FixtureOptions { WithExternalLevel = false });
			Project project = Documents.ProjectOf(fixture);
			string source = Path.GetFullPath(workspace.PathOf("incoming/Foreign"));

			_ = Prj2Fixtures.Write(Path.Combine(source, "Main.prj2"));

			LevelImportResult result = await _importer.ImportAsync(project, Request(source, LevelImportMode.CopySpecifiedFile) with { DataFileName = "tide_pool" });

			LevelSettings settings = Prj2Fixtures.ReadSettings(Path.Combine(result.Level.Directory, "Main.prj2"));

			Assert.AreEqual(setup[engineId].LevelFormat, settings.GameVersion.ToString(), engineId);
			Assert.AreEqual(setup[engineId].GameExecutable, fixture.Relative(settings.MakeAbsolute(settings.GameExecutableFilePath)), engineId);
			Assert.AreEqual(setup[engineId].ScriptDirectory, fixture.Relative(settings.MakeAbsolute(settings.ScriptDirectory)), engineId);
			Assert.AreEqual(setup[engineId].GameLevelFile, fixture.Relative(settings.MakeAbsolute(settings.GameLevelFilePath)), engineId);
		}
	}
}
