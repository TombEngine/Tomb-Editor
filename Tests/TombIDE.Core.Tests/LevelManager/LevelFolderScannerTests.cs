using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// The scan of the levels folder when a project is opened: folders that are already registered are skipped, a folder with a level file
/// becomes a level and its files get the game settings of the project, folders with only backups are skipped, and a file that lies directly in the levels folder is reported.
/// </summary>
[TestClass]
public class LevelFolderScannerTests
{
	private readonly LevelFolderScanner _scanner = new();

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

		Prj2Fixtures.WriteRealFilesFor(fixture);

		Project project = Documents.ProjectOf(fixture);

		new ProjectFileWriter().WriteAsync(project.FilePath, project.Document).GetAwaiter().GetResult();

		return (fixture, project);
	}

	[TestMethod]
	public async Task AFolderWithALevelFileBecomesALevelAndItsFilesGetTheSettingsOfTheProject()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string prj2 = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave.prj2"));

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreEqual(1, result.AddedLevels.Count);
		Assert.AreEqual(new LevelEntry("Fresh Cave", "Levels/Fresh Cave", null), result.AddedLevels[0]);
		Assert.AreEqual(4, result.Project.Document.Levels.Count);
		Assert.AreEqual("Engine/tomb4.exe", Prj2Fixtures.Describe(prj2, fixture).GameExecutable);
		Assert.AreEqual("TR4", Prj2Fixtures.Describe(prj2, fixture).LevelFormat);
		CollectionAssert.AreEqual(new[] { "Fresh Cave.prj2" }, Directory.GetFiles(fixture.Absolute("Levels/Fresh Cave")).Select(Path.GetFileName).ToArray(), "Nothing is written beside the files of the level");
		Assert.AreEqual(result.Project.Document, new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document, "The project file lists the new level");
	}

	[TestMethod]
	public async Task TheFoldersThatTheProjectListsAreSkipped()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string moss = fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2");
		DateTime before = File.GetLastWriteTimeUtc(moss);
		string[] snapshot = Scenarios.Snapshot(fixture.Root);

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreEqual(0, result.AddedLevels.Count);
		Assert.AreSame(project, result.Project);
		Assert.AreEqual(before, File.GetLastWriteTimeUtc(moss));
		CollectionAssert.AreEqual(snapshot, Scenarios.Snapshot(fixture.Root), "Nothing is written when nothing is found");
	}

	[TestMethod]
	public async Task AFolderWithOnlyBackupsOfTheLevelEditorIsNotALevel()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Only Backups/Cave 2024-05-06 10-30.backup.prj2"));
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Only Backups/Cave.backup.prj2"));
		_ = Directory.CreateDirectory(fixture.Absolute("Levels/Nothing Here"));
		FixtureProjects.WriteText(fixture.Root, "Levels/Just Notes/notes.txt");

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreEqual(0, result.AddedLevels.Count);
		Assert.IsFalse(File.Exists(fixture.Absolute("Levels/Only Backups/project.trlvl")), "No level file is written for a folder that is not a level");
	}

	[TestMethod]
	public async Task TheBackupsOfAFolderThatIsALevelKeepTheirSettings()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string backup = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave 2024-05-06 10-30.backup.prj2"));
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave.prj2"));
		string before = Prj2Fixtures.Describe(backup, fixture).GameExecutable;

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreEqual(1, result.AddedLevels.Count);
		Assert.AreEqual(before, Prj2Fixtures.Describe(backup, fixture).GameExecutable);
	}

	[TestMethod]
	public async Task AFolderThatHasALevelFileKeepsTheNameInIt()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string folder = fixture.Absolute("Levels/Folder Name");

		_ = Prj2Fixtures.Write(Path.Combine(folder, "Main.prj2"));
		FixtureProjects.WriteText(folder, "project.trlvl", "<LevelProject><Name>Chosen Name</Name><StartupFile>Main.prj2</StartupFile></LevelProject>");

		string trlvl = File.ReadAllText(Path.Combine(folder, "project.trlvl"));

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreEqual(new LevelEntry("Chosen Name", "Levels/Folder Name", "Main.prj2"), result.AddedLevels.Single());
		Assert.AreEqual(trlvl, File.ReadAllText(Path.Combine(folder, "project.trlvl")), "The level file is not rewritten");
	}

	[TestMethod]
	public async Task AFolderWithSeveralLevelFilesIsNamedAfterItsFolder()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string folder = fixture.Absolute("Levels/Two Files");

		_ = Prj2Fixtures.Write(Path.Combine(folder, "Main.prj2"));
		FixtureProjects.WriteText(folder, "a.trlvl", "<LevelProject><Name>A</Name></LevelProject>");
		FixtureProjects.WriteText(folder, "b.trlvl", "<LevelProject><Name>B</Name></LevelProject>");

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreEqual("Two Files", result.AddedLevels.Single().Name);
		Assert.AreEqual(2, Directory.GetFiles(folder, "*.trlvl").Length);
	}

	[TestMethod]
	public async Task AStartupFileOfTheLevelFileThatIsGoneIsLeftOut()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string folder = fixture.Absolute("Levels/Folder Name");

		_ = Prj2Fixtures.Write(Path.Combine(folder, "Main.prj2"));
		FixtureProjects.WriteText(folder, "project.trlvl", "<LevelProject><Name>Chosen Name</Name><StartupFile>Old.prj2</StartupFile></LevelProject>");

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreEqual(new LevelEntry("Chosen Name", "Levels/Folder Name", null), result.AddedLevels.Single());
	}

	[TestMethod]
	public async Task AFileThatLiesDirectlyInTheLevelsFolderIsReportedAndIsNotALevel()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string floating = Prj2Fixtures.Write(fixture.Absolute("Levels/Floating.prj2"));
		string floatingBackup = Prj2Fixtures.Write(fixture.Absolute("Levels/Floating 2024-05-06 10-30.backup.prj2"));

		LevelScanResult result = await _scanner.ScanAsync(project);

		CollectionAssert.AreEquivalent(new[] { floating, floatingBackup }, result.StrayPrj2Files.ToArray(), "Backups are reported too");
		Assert.AreEqual(0, result.AddedLevels.Count);
	}

	[TestMethod]
	public async Task StrayFilesAreReportedWhenALevelIsFoundToo()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Floating.prj2"));
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Cave.prj2"));

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreEqual(1, result.AddedLevels.Count);
		Assert.AreEqual(1, result.StrayPrj2Files.Count);
	}

	[TestMethod]
	public async Task WithoutTheUpdateTheFilesAreLeftAlone()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string prj2 = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave.prj2"));
		string before = Prj2Fixtures.Describe(prj2, fixture).GameExecutable;

		LevelScanResult result = await _scanner.ScanAsync(project, updateGameSettings: false);

		Assert.AreEqual(1, result.AddedLevels.Count);
		Assert.AreEqual(before, Prj2Fixtures.Describe(prj2, fixture).GameExecutable);
	}

	[TestMethod]
	public async Task ALevelThatCannotBeReadIsReportedAndStillListed()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		FixtureProjects.WriteText(fixture.Root, "Levels/Broken Cave/Broken.prj2", "not a level");
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave.prj2"));

		LevelScanResult result = await _scanner.ScanAsync(project);

		CollectionAssert.AreEquivalent(new[] { "Broken Cave", "Fresh Cave" }, result.AddedLevels.Select(static level => level.Name).ToArray());
		Assert.AreEqual(1, result.Failures.Count);
		StringAssert.EndsWith(result.Failures[0].FilePath, "Broken.prj2");
	}

	[TestMethod]
	public async Task ALevelThatIsRepairedByTheScanIsReported()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string prj2 = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave.prj2"));

		Prj2Fixtures.AddGhostBlockOfAnOlderVersion(prj2);

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreEqual(prj2, result.Repairs.Single().FilePath);
		Assert.AreEqual(0, (await _scanner.ScanAsync(result.Project)).Repairs.Count);
	}

	[TestMethod]
	public async Task ASecondScanFindsNothingAndWritesNothing()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave.prj2"));

		LevelScanResult first = await _scanner.ScanAsync(project);
		string[] snapshot = Scenarios.Snapshot(fixture.Root);

		LevelScanResult second = await _scanner.ScanAsync(first.Project);

		Assert.AreEqual(0, second.AddedLevels.Count);
		CollectionAssert.AreEqual(snapshot, Scenarios.Snapshot(fixture.Root));
	}

	[TestMethod]
	public async Task ALevelsFolderThatIsGoneIsNothingToScan()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		Directory.Delete(fixture.Absolute("Levels"), recursive: true);

		LevelScanResult result = await _scanner.ScanAsync(project);

		Assert.AreSame(project, result.Project);
		Assert.AreEqual(0, result.AddedLevels.Count);
		Assert.AreEqual(0, result.StrayPrj2Files.Count);
	}

	[TestMethod]
	public async Task TheNewLevelsComeInTheOrderOfTheirFolders()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Zeta/Zeta.prj2"));
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Alpha/Alpha.prj2"));
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Mid/Mid.prj2"));

		LevelScanResult result = await _scanner.ScanAsync(project);

		CollectionAssert.AreEqual(new[] { "Alpha", "Mid", "Zeta" }, result.AddedLevels.Select(static level => level.Name).ToArray());
		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault", "Alpha", "Mid", "Zeta" }, result.Project.Document.Levels.Select(static level => level.Name).ToArray(), "The new levels follow the ones that were listed");
	}

	[TestMethod]
	public async Task TheScanReportsProgressForEveryFolder()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		var reports = new List<LevelScanProgress>();

		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave.prj2"));

		_ = await _scanner.ScanAsync(project, progress: new ImmediateProgress<LevelScanProgress>(reports.Add));

		Assert.AreEqual(new LevelScanProgress(0, 3, null), reports[0]);
		Assert.AreEqual(3, reports[^1].Processed);
		Assert.AreEqual(4, reports.Count);
	}

	[TestMethod]
	public async Task ACanceledScanWritesNoProjectFile()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string text = File.ReadAllText(project.FilePath);
		using var cancellation = new CancellationTokenSource();

		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave.prj2"));
		cancellation.Cancel();

		await Cancellation.ExpectAsync(() => _scanner.ScanAsync(project, cancellationToken: cancellation.Token));

		Assert.AreEqual(text, File.ReadAllText(project.FilePath));
	}

	[TestMethod]
	public async Task EveryEngineGetsItsOwnGameSettingsInTheFilesOfANewLevel()
	{
		var setup = ExpectedResults.Load<Dictionary<string, LevelSetupExpectation>>("level-setup.json");

		foreach (string engineId in EngineIds.All)
		{
			using var workspace = new FixtureWorkspace();
			FixtureProject fixture = workspace.CreateProject(engineId, new FixtureOptions { WithExternalLevel = false });
			Project project = Documents.ProjectOf(fixture);
			string prj2 = Prj2Fixtures.Write(fixture.Absolute("Levels/Fresh Cave/Fresh Cave.prj2"));

			_ = await _scanner.ScanAsync(project);

			(string format, _, string executable, string scripts, _) = Prj2Fixtures.Describe(prj2, fixture);

			Assert.AreEqual(setup[engineId].LevelFormat, format, engineId);
			Assert.AreEqual(setup[engineId].GameExecutable, executable, engineId);
			Assert.AreEqual(setup[engineId].ScriptDirectory, scripts, engineId);
		}
	}
}
