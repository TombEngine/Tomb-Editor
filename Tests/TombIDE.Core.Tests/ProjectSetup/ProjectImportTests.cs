using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.ProjectSetup;

/// <summary>
/// Importing a project: the plan for the page, the backup of the levels, the change of the game settings of their <c>.prj2</c> files, and the project file. The
/// expected game settings are those that the legacy code gave a new level (the shared <c>level-setup.json</c>).
/// </summary>
[TestClass]
public class ProjectImportTests
{
	private static readonly Dictionary<string, LevelSetupExpectation> s_setup = ExpectedResults.Load<Dictionary<string, LevelSetupExpectation>>("level-setup.json");

	private readonly ProjectImporter _importer = new(EngineCatalog.BuiltIn);

	private FixtureWorkspace _workspace = null!;

	public static IEnumerable<object[]> EngineKeys
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	// A project folder as the legacy IDE left it, without a project file of the current format, and with real level files.
	private FixtureProject CreateUnimportedProject(string engineId, FixtureOptions? options = null, string name = "Fixture Project")
	{
		FixtureProject fixture = _workspace.CreateProject(engineId, options ?? new FixtureOptions { WithExternalLevel = false }, name);

		File.Delete(fixture.TrprojPath);
		Prj2Fixtures.WriteRealFilesFor(fixture);

		return fixture;
	}

	private ImportProjectRequest RequestFor(ProjectImportPlan plan, string? name = null)
		=> new()
		{
			Detected = plan.Detected,
			Name = name ?? plan.Name,
			Engine = plan.Engines.Count <= 1 ? null : plan.Engines[0],
			LevelsFolder = plan.LevelsFolder,
			ScriptFolder = plan.ScriptFolder
		};

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public async Task ImportingAProjectFolderGivesAProjectThatOpens(string engineId)
	{
		FixtureProject fixture = CreateUnimportedProject(engineId);

		ProjectImportPlan plan = _importer.Plan(fixture.Root);
		ProjectImportResult result = await _importer.ImportAsync(RequestFor(plan));
		Project project = result.Project;

		Assert.AreEqual(engineId, project.Document.Engine);
		Assert.AreEqual("Fixture Project", project.Name);
		Assert.AreEqual(fixture.Absolute("Fixture Project.trproj"), project.FilePath);
		Assert.IsNull(project.FindProblem());
		Assert.AreEqual(0, result.Failures.Count);

		ProjectFileContent reread = new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath);

		Assert.AreEqual(ProjectFileFormat.Json, reread.Format);
		Assert.AreEqual(project.Document, reread.Document);
		Assert.AreEqual(EngineCatalog.BuiltIn.Get(engineId).Script.AllowsCustomFolder, reread.Document.ScriptFolder is not null, "A classic engine stores the script folder that was found; a fixed one stores none");
	}

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public async Task ImportingChangesTheGameSettingsOfTheLevelFilesToThoseOfTheProject(string engineId)
	{
		FixtureProject fixture = CreateUnimportedProject(engineId);
		LevelSetupExpectation expected = s_setup[engineId];
		string prj2 = fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2");

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

		(string levelFormat, string gameDirectory, string executable, string scripts, string dataFolder) = Prj2Fixtures.Describe(prj2, fixture);

		Assert.AreEqual(expected.LevelFormat, levelFormat);
		Assert.AreEqual(expected.GameDirectory, gameDirectory);
		Assert.AreEqual(expected.GameExecutable, executable);
		Assert.AreEqual(expected.ScriptDirectory, scripts);
		Assert.AreEqual(Path.GetDirectoryName(expected.GameLevelFile)?.Replace('\\', '/'), dataFolder);
		Assert.AreEqual(2, result.Prj2FilesUpdated, "Both levels of the fixture changed");
	}

	[TestMethod]
	public async Task EveryPrj2FileBelowTheLevelsFolderIsUpdatedAndNoBackupOfTheEditorIs()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string floating = Prj2Fixtures.Write(fixture.Absolute("Levels/Floating.prj2"));
		string deep = Prj2Fixtures.Write(fixture.Absolute("Levels/Moss Garden/Deep/Deeper.prj2"));
		string backup = Prj2Fixtures.Write(fixture.Absolute("Levels/Moss Garden/Moss Garden 2024-05-06 10-30.backup.prj2"));
		string outside = Prj2Fixtures.Write(fixture.Absolute("Elsewhere/Outside.prj2"));
		string backupBefore = Prj2Fixtures.Describe(backup, fixture).GameExecutable;
		string outsideBefore = Prj2Fixtures.Describe(outside, fixture).GameExecutable;

		_ = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

		Assert.AreEqual("Engine/tomb4.exe", Prj2Fixtures.Describe(floating, fixture).GameExecutable);
		Assert.AreEqual("Engine/tomb4.exe", Prj2Fixtures.Describe(deep, fixture).GameExecutable);
		Assert.AreEqual(backupBefore, Prj2Fixtures.Describe(backup, fixture).GameExecutable, "A backup of the level editor keeps what it has");
		Assert.AreEqual(outsideBefore, Prj2Fixtures.Describe(outside, fixture).GameExecutable, "A file outside of the levels folder is not touched");
	}

	[TestMethod]
	public async Task ALevelsFolderAboveTheProjectFolderIsRefused_AndTheLevelsOfOtherProjectsAreNotTouched()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string neighbor = Prj2Fixtures.Write(Path.Combine(fixture.Parent, "Neighbour", "Levels", "Theirs.prj2"));
		string neighborBefore = Prj2Fixtures.Describe(neighbor, fixture).GameExecutable;
		ImportProjectRequest request = RequestFor(_importer.Plan(fixture.Root)) with { LevelsFolder = fixture.Parent };

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(request));

		Assert.AreEqual(ProjectSetupProblem.FoldersOverlap, exception.Problem);
		Assert.AreEqual(neighborBefore, Prj2Fixtures.Describe(neighbor, fixture).GameExecutable);
		Assert.AreEqual(0, Directory.GetFiles(fixture.Root, "*.trproj").Length, "Nothing was imported");
	}

	[TestMethod]
	public async Task ABackupHasTheLevelFilesWithTheirFoldersAndTheOriginalSettings()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Moss Garden/Moss Garden 2024-05-06 10-30.backup.prj2"));
		_ = FixtureProjects.WriteText(fixture.Root, "Levels/Moss Garden/notes.txt", "notes");
		string original = Prj2Fixtures.Describe(fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2"), fixture).GameExecutable;

		ProjectImportPlan plan = _importer.Plan(fixture.Root);

		Assert.AreEqual(2, plan.Prj2FileCount);
		Assert.AreEqual(fixture.Absolute("Levels_BACKUP"), plan.BackupFolder);

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(plan) with { BackupLevels = true });

		Assert.AreEqual(fixture.Absolute("Levels_BACKUP"), result.BackupFolder);
		Assert.IsTrue(File.Exists(fixture.Absolute("Levels_BACKUP/Moss Garden/Moss Garden.prj2")));
		Assert.IsTrue(File.Exists(fixture.Absolute("Levels_BACKUP/Salt Cellar/Salt Cellar.prj2")));
		Assert.IsFalse(File.Exists(fixture.Absolute("Levels_BACKUP/Moss Garden/Moss Garden 2024-05-06 10-30.backup.prj2")), "The backups of the editor are not copied");
		Assert.IsFalse(File.Exists(fixture.Absolute("Levels_BACKUP/Moss Garden/notes.txt")), "Only .prj2 files are copied");
		Assert.IsFalse(File.Exists(fixture.Absolute("Levels_BACKUP/Moss Garden/project.trlvl")));
		Assert.AreEqual(original, Prj2Fixtures.Describe(fixture.Absolute("Levels_BACKUP/Moss Garden/Moss Garden.prj2"), fixture).GameExecutable, "The backup has the settings from before");
		Assert.AreEqual("Engine/tomb4.exe", Prj2Fixtures.Describe(fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2"), fixture).GameExecutable);
	}

	[TestMethod]
	public async Task EveryBackupGetsAFolderOfItsOwn()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);

		_ = Directory.CreateDirectory(fixture.Absolute("Levels_BACKUP"));
		_ = Directory.CreateDirectory(fixture.Absolute("Levels_BACKUP_2"));

		Assert.AreEqual(fixture.Absolute("Levels_BACKUP_3"), _importer.Plan(fixture.Root).BackupFolder);

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)) with { BackupLevels = true });

		Assert.AreEqual(fixture.Absolute("Levels_BACKUP_3"), result.BackupFolder);
		Assert.AreEqual(0, Directory.GetFileSystemEntries(fixture.Absolute("Levels_BACKUP")).Length, "An earlier backup is not touched");
		CollectionAssert.AreEquivalent(new[] { "Levels_BACKUP", "Levels_BACKUP_2", "Levels_BACKUP_3" }, Directory.GetDirectories(fixture.Root, "Levels_BACKUP*").Select(Path.GetFileName).ToArray(), "No incomplete backup is left");
	}

	[TestMethod]
	public async Task WithoutTheBackupOptionNoBackupIsMade()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

		Assert.IsNull(result.BackupFolder);
		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels_BACKUP")));
	}

	[TestMethod]
	public async Task AFolderWithNoLevelFilesHasNothingToBackUp()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trle, new FixtureOptions { WithExternalLevel = false });

		File.Delete(fixture.TrprojPath);
		Directory.Delete(fixture.Absolute("Levels"), recursive: true);
		_ = Directory.CreateDirectory(fixture.Absolute("Levels"));

		ProjectImportPlan plan = _importer.Plan(fixture.Root);
		ProjectImportResult result = await _importer.ImportAsync(RequestFor(plan) with { BackupLevels = true });

		Assert.AreEqual(0, plan.Prj2FileCount);
		Assert.IsNull(plan.BackupFolder);
		Assert.IsNull(result.BackupFolder);
		Assert.AreEqual(0, result.Prj2FilesUpdated);
	}

	[TestMethod]
	public async Task AProjectWithoutALevelsFolderGetsTheSuggestedOne()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trle, new FixtureOptions { WithExternalLevel = false });

		File.Delete(fixture.TrprojPath);
		Directory.Delete(fixture.Absolute("Levels"), recursive: true);

		ProjectImportPlan plan = _importer.Plan(fixture.Root);

		Assert.IsTrue(plan.LevelsFolderIsSuggested);
		Assert.AreEqual(fixture.Absolute("Levels"), plan.LevelsFolder);

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(plan));

		Assert.IsTrue(Directory.Exists(fixture.Absolute("Levels")), "The folder is created");
		Assert.AreEqual("Levels", result.Project.Document.LevelsFolder);
	}

	[TestMethod]
	public void AnExistingLevelsFolderIsNotASuggestion()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle, new FixtureOptions { LevelsFolderName = "maps", WithExternalLevel = false });

		ProjectImportPlan plan = _importer.Plan(fixture.Root);

		Assert.IsFalse(plan.LevelsFolderIsSuggested);
		Assert.AreEqual(fixture.Absolute("maps"), plan.LevelsFolder);
	}

	[TestMethod]
	public async Task AnotherLevelsFolderAndAnotherScriptFolderAreStored()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trng);
		string levels = _workspace.PathOf("elsewhere/My Levels");
		string scripts = _workspace.PathOf("elsewhere/My Scripts");

		FixtureProjects.WriteText(scripts, "Script.txt");
		FixtureProjects.WriteText(scripts, "English.txt");

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)) with { LevelsFolder = levels, ScriptFolder = scripts });

		Assert.AreEqual(Path.GetFullPath(levels), result.Project.LevelsDirectory);
		Assert.AreEqual(Path.GetFullPath(scripts), result.Project.ScriptDirectory);
		Assert.IsTrue(Directory.Exists(levels));
	}

	[TestMethod]
	public async Task AnEngineWithAFixedScriptFolderIgnoresAnotherOne()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Ten);

		ProjectImportPlan plan = _importer.Plan(fixture.Root);
		ProjectImportResult result = await _importer.ImportAsync(RequestFor(plan) with { ScriptFolder = _workspace.PathOf("elsewhere") });

		Assert.IsTrue(plan.ScriptFolderIsFixed);
		Assert.IsNull(result.Project.Document.ScriptFolder);
		Assert.AreEqual(fixture.Absolute("Engine/Scripts"), result.Project.ScriptDirectory);
	}

	[TestMethod]
	public async Task TheDetectedPluginsFolderIsTheDefaultAndACustomOneIsStored()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trng);
		string plugins = _workspace.PathOf("elsewhere/My Plugins");

		ProjectImportPlan plan = _importer.Plan(fixture.Root);
		ProjectImportResult standard = await _importer.ImportAsync(RequestFor(plan));

		Assert.IsNull(standard.Project.Document.PluginsFolder);
		Assert.AreEqual(fixture.Absolute("Plugins"), standard.Project.PluginsDirectory);

		File.Delete(standard.Project.FilePath);

		ProjectImportResult custom = await _importer.ImportAsync(RequestFor(plan) with { PluginsFolder = plugins });

		Assert.AreEqual(Path.GetFullPath(plugins), custom.Project.PluginsDirectory);
		Assert.IsTrue(Directory.Exists(plugins), "The plugins folder is created");
	}

	[TestMethod]
	public async Task AFileThatAlreadyHasTheSettingsIsNotWrittenAgain()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string prj2 = fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2");
		Project project = (await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)))).Project;
		DateTime before = File.GetLastWriteTimeUtc(prj2);

		Thread.Sleep(50);

		Assert.IsFalse(Prj2GameSettings.Update(prj2, project).IsWritten);
		Assert.AreEqual(before, File.GetLastWriteTimeUtc(prj2));
	}

	[TestMethod]
	public async Task AFileThatIsUpdatedKeepsItsTimeOfTheLastChange()
	{
		// The level opens the file that was changed last; an update of the settings is not a change of the user.
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string prj2 = fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2");
		DateTime stamp = new(2024, 3, 4, 5, 6, 7, DateTimeKind.Utc);

		File.SetLastWriteTimeUtc(prj2, stamp);

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

		Assert.IsTrue(result.Prj2FilesUpdated >= 1);
		Assert.AreEqual(stamp, File.GetLastWriteTimeUtc(prj2));
	}

	[TestMethod]
	public async Task AFileThatCannotBeReadIsReportedAndTheOthersAreStillUpdated()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string broken = fixture.Absolute("Levels/Salt Cellar/Salt Cellar.prj2");

		File.WriteAllText(broken, "this is not a level");

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

		Assert.AreEqual(1, result.Failures.Count);
		Assert.AreEqual(broken, result.Failures[0].FilePath);
		Assert.AreEqual(1, result.Prj2FilesUpdated);
		Assert.IsTrue(File.Exists(result.Project.FilePath), "The project is imported");
		Assert.AreEqual("this is not a level", File.ReadAllText(broken), "The file is left as it was");
	}

	[TestMethod]
	public async Task AReadOnlyFileIsReportedAndLeftAsItIs()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string locked = fixture.Absolute("Levels/Salt Cellar/Salt Cellar.prj2");
		byte[] before = File.ReadAllBytes(locked);
		string[] filesBefore = FilesBeside(locked);

		File.SetAttributes(locked, FileAttributes.ReadOnly);

		try
		{
			ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

			Assert.AreEqual(1, result.Failures.Count);
			Assert.AreEqual(locked, result.Failures[0].FilePath);
			Assert.AreEqual(1, result.Prj2FilesUpdated);
			CollectionAssert.AreEqual(before, File.ReadAllBytes(locked), "The file is left as it was");
			CollectionAssert.AreEqual(filesBefore, FilesBeside(locked), "No temporary file is left");
		}
		finally
		{
			File.SetAttributes(locked, FileAttributes.Normal);
		}
	}

	[TestMethod]
	public async Task ALevelOfANewerVersionIsReportedAndLosesNothing()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string newer = fixture.Absolute("Levels/Salt Cellar/Salt Cellar.prj2");

		Prj2Fixtures.AddDataOfANewerVersion(newer);

		byte[] before = File.ReadAllBytes(newer);
		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

		Assert.AreEqual(1, result.Failures.Count);
		Assert.AreEqual(newer, result.Failures[0].FilePath);
		CollectionAssert.AreEqual(before, File.ReadAllBytes(newer), "The file is left as it was");
	}

	[TestMethod]
	public async Task ALevelThatIsRepairedWhenItIsUpdatedIsReportedOnce()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string old = fixture.Absolute("Levels/Salt Cellar/Salt Cellar.prj2");

		Prj2Fixtures.AddGhostBlockOfAnOlderVersion(old);

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

		Assert.AreEqual(0, result.Failures.Count);
		Assert.AreEqual(old, result.Repairs.Single().FilePath);
		StringAssert.Contains(result.Repairs[0].Message, "ghost blocks on diagonal walls");
		StringAssert.Contains(result.Repairs[0].Message, "[2, 3]");

		Assert.IsNull(Prj2Loader.LoadFromPrj2(old, null, CancellationToken.None, new Prj2Loader.Settings()).RepairMessage, "The file holds the repaired level, so the level editor does not tell it.");
	}

	[TestMethod]
	public async Task AnUpdatedFileIsReplacedWithoutATemporaryFileLeftBeside()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string prj2 = fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2");
		string[] filesBefore = FilesBeside(prj2);

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

		Assert.IsTrue(result.Prj2FilesUpdated >= 1);
		Assert.IsFalse(Prj2GameSettings.Update(prj2, result.Project).IsWritten, "The file that was written has the settings");
		CollectionAssert.AreEqual(filesBefore, FilesBeside(prj2), "No temporary file is left");
	}

	[TestMethod]
	public async Task AnUpdatedFileKeepsTheDataOfTheExtensions()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string prj2 = fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2");
		Level level = Prj2Loader.LoadFromPrj2(prj2, null, CancellationToken.None, new Prj2Loader.Settings());

		level.ExtensionParts = ExtensionParts.None.With(new ExtensionPart("sample.notes", "Room Notes", 1, new byte[] { 1, 2 }));
		Prj2Writer.SaveToPrj2(prj2, level);

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)));

		Assert.AreEqual(0, result.Failures.Count);
		Assert.IsFalse(Prj2GameSettings.Update(prj2, result.Project).IsWritten, "The import wrote the file.");

		ExtensionParts parts = Prj2Loader.LoadFromPrj2(prj2, null, CancellationToken.None, new Prj2Loader.Settings()).ExtensionParts;

		CollectionAssert.AreEqual(new byte[] { 1, 2 }, parts.Find("sample.notes")?.Content.ToArray());
	}

	private static string[] FilesBeside(string file)
		=> [.. Directory.GetFiles(Path.GetDirectoryName(file) ?? string.Empty).Select(Path.GetFileName).OfType<string>().Order(StringComparer.OrdinalIgnoreCase)];

	[TestMethod]
	public async Task ProgressCountsTheFilesOfTheLevelsFolder()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		var reports = new List<ProjectImportProgress>();

		_ = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)), new ImmediateProgress<ProjectImportProgress>(reports.Add));

		Assert.AreEqual(new ProjectImportProgress(0, 2, null), reports[0]);
		Assert.AreEqual(2, reports[^1].Processed);
		Assert.AreEqual(2, reports[^1].Total);
		Assert.AreEqual(3, reports.Count);
	}

	[TestMethod]
	public async Task ACanceledImportWritesNoProjectFile()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		using var cancellation = new CancellationTokenSource();
		var progress = new ImmediateProgress<ProjectImportProgress>(report =>
		{
			if (report.Processed == 1)
				cancellation.Cancel();
		});

		await Cancellation.ExpectAsync(() => _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)), progress, cancellation.Token));

		Assert.IsFalse(File.Exists(fixture.Absolute("Fixture Project.trproj")));
	}

	[TestMethod]
	public async Task TheEngineIsChosenWhenTheFilesDoNotDecide()
	{
		// An executable that two engines have, and no file that tells them apart.
		string root = _workspace.PathOf("Ambiguous");
		VersionResource.WriteStampedFile(Path.Combine(root, "Engine", "TRX.exe"), productVersion: FixtureProjects.TrxProductVersion);
		FixtureProjects.WriteText(root, "Engine/cfg/gameflow.json5");
		_ = Directory.CreateDirectory(Path.Combine(root, "Levels"));

		ProjectImportPlan plan = _importer.Plan(root);

		Assert.IsTrue(plan.Engines.Count > 1, string.Join(",", plan.Engines));

		ImportProjectRequest request = RequestFor(plan) with { Engine = null };

		ProjectSetupException none = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(request));

		Assert.AreEqual(ProjectSetupProblem.EngineNotChosen, none.Problem);

		ProjectSetupException wrong = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(request with { Engine = EngineIds.Trle }));

		Assert.AreEqual(ProjectSetupProblem.EngineNotPossible, wrong.Problem);

		ProjectImportResult result = await _importer.ImportAsync(request with { Engine = plan.Engines[1] });

		Assert.AreEqual(plan.Engines[1], result.Project.Document.Engine);
	}

	[TestMethod]
	public async Task AnEngineThatWasDetectedCannotBeChangedToAnother()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)) with { Engine = EngineIds.Ten }));

		Assert.AreEqual(ProjectSetupProblem.EngineNotPossible, exception.Problem);
	}

	[TestMethod]
	public async Task AFolderWithoutAnEngineCannotBeImported()
	{
		string root = _workspace.PathOf("Empty");

		_ = Directory.CreateDirectory(root);

		ProjectImportPlan plan = _importer.Plan(root);

		Assert.AreEqual(0, plan.Engines.Count);

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(RequestFor(plan)));

		Assert.AreEqual(ProjectSetupProblem.EngineNotChosen, exception.Problem);
	}

	[TestMethod]
	[DataRow("", ProjectSetupProblem.InvalidName)]
	[DataRow("   ", ProjectSetupProblem.InvalidName)]
	[DataRow("Engine", ProjectSetupProblem.ReservedName)]
	[DataRow(" engine ", ProjectSetupProblem.ReservedName)]
	public async Task ABadNameIsRefused(string name, ProjectSetupProblem problem)
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root), name)));

		Assert.AreEqual(problem, exception.Problem);
	}

	[TestMethod]
	public async Task ANameThatIsNotAFileNameIsKeptAndTheProjectFileIsSanitized()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);

		ProjectImportResult result = await _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root), "Raid: the <Tomb>"));

		Assert.AreEqual("Raid: the <Tomb>", result.Project.Name);
		Assert.AreEqual(fixture.Absolute("Raid_ the _Tomb_.trproj"), result.Project.FilePath);
	}

	[TestMethod]
	public async Task AProjectFileThatIsAlreadyThereIsNotReplaced()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);

		File.WriteAllText(fixture.Absolute("Fixture Project.trproj"), "mine");

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root))));

		Assert.AreEqual(ProjectSetupProblem.ProjectFileExists, exception.Problem);
		Assert.AreEqual("mine", File.ReadAllText(fixture.Absolute("Fixture Project.trproj")));
	}

	[TestMethod]
	public async Task AFolderThatHasAProjectFileOfAnotherNameIsNotImportedASecondTime()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string other = fixture.Absolute("Older Name.trproj");

		File.WriteAllText(other, "mine");

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root))));

		Assert.AreEqual(ProjectSetupProblem.ProjectFileExists, exception.Problem);
		Assert.AreEqual(other, exception.Detail);
		CollectionAssert.AreEqual(new[] { other }, Directory.GetFiles(fixture.Root, "*.trproj"), "No second project file is written.");
	}

	[TestMethod]
	public void AProjectFileThatCannotBeReadIsFoundAllTheSame()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		string file = fixture.Absolute("Locked.trproj");

		File.WriteAllText(file, "{}");

		using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			Assert.AreEqual(file, ImportFolderResolver.FindProjectFiles(fixture.Root).Single().Path, "The folder is a project; the page opens it instead of importing it again.");
	}

	[TestMethod]
	public async Task AFolderThatIsGoneCannotBeImported()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);
		ImportProjectRequest request = RequestFor(_importer.Plan(fixture.Root));

		Directory.Delete(fixture.Root, recursive: true);

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(request));

		Assert.AreEqual(ProjectSetupProblem.FolderMissing, exception.Problem);
	}

	[TestMethod]
	public async Task ALevelsFolderThatIsNotNamedIsRefused()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(RequestFor(_importer.Plan(fixture.Root)) with { LevelsFolder = " " }));

		Assert.AreEqual(ProjectSetupProblem.FolderNotNamed, exception.Problem);
	}

	[TestMethod]
	public async Task AClassicProjectWhoseScriptFolderWasNotFoundMustNameOne()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trle);

		Directory.Delete(fixture.Absolute("Script"), recursive: true);

		ProjectImportPlan plan = _importer.Plan(fixture.Root);

		Assert.IsNull(plan.ScriptFolder);

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _importer.ImportAsync(RequestFor(plan)));

		Assert.AreEqual(ProjectSetupProblem.FolderNotNamed, exception.Problem);
		Assert.IsFalse(File.Exists(fixture.Absolute("Fixture Project.trproj")));
	}

	[TestMethod]
	public void PlanningOnlyReads()
	{
		FixtureProject fixture = CreateUnimportedProject(EngineIds.Trng);
		string[] before = Scenarios.Snapshot(fixture.Root);

		_ = _importer.Plan(fixture.Root);

		CollectionAssert.AreEqual(before, Scenarios.Snapshot(fixture.Root));
	}
}
