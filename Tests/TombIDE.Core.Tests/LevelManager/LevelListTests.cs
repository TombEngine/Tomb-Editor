using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// The list of levels: the order, the removal of a level (the folder goes to the recycle bin only for a level inside the levels folder), the main <c>.prj2</c>
/// file of a level, and the check of the levels. The recycle bin is replaced by a recorder, so that the tests never touch the real one.
/// </summary>
[TestClass]
public class LevelListTests
{
	private readonly RecordingRecycler _recycler = new();

	private FixtureWorkspace _workspace = null!;
	private LevelListService _list = null!;

	[TestInitialize]
	public void CreateWorkspace()
	{
		_workspace = new FixtureWorkspace();
		_list = new LevelListService(_recycler);
	}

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

	private static ProjectLevel Find(Project project, string name)
		=> project.ListLevels().Single(level => level.Name == name);

	private static string[] Names(Project project)
		=> [.. project.Document.Levels.Select(static level => level.Name)];

	private static string[] Names(Project project, ProjectFileReader reader)
		=> [.. reader.Read(project.FilePath).Document.Levels.Select(static level => level.Name)];

	[TestMethod]
	public async Task ALevelMovesToAnotherPositionAndTheOrderIsSaved()
	{
		(_, Project project) = CreateProject();

		Project moved = await _list.MoveAsync(project, Find(project, "Harbor Vault"), 0);

		CollectionAssert.AreEqual(new[] { "Harbor Vault", "Moss Garden", "Salt Cellar" }, Names(moved));
		CollectionAssert.AreEqual(new[] { "Harbor Vault", "Moss Garden", "Salt Cellar" }, Names(moved, new ProjectFileReader(EngineCatalog.BuiltIn)));
	}

	[TestMethod]
	public async Task APositionOutsideTheListIsTheFirstOrTheLast()
	{
		(_, Project project) = CreateProject();

		Project first = await _list.MoveAsync(project, Find(project, "Salt Cellar"), -5);
		Project last = await _list.MoveAsync(project, Find(project, "Moss Garden"), 99);

		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Moss Garden", "Harbor Vault" }, Names(first));
		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Harbor Vault", "Moss Garden" }, Names(last));
	}

	[TestMethod]
	public async Task MovingALevelByAnOffsetStopsAtTheEnds()
	{
		(_, Project project) = CreateProject();

		Project down = await _list.MoveByAsync(project, Find(project, "Moss Garden"), 1);
		Project upAtTheTop = await _list.MoveByAsync(project, Find(project, "Moss Garden"), -1);

		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Moss Garden", "Harbor Vault" }, Names(down));
		Assert.AreSame(project, upAtTheTop, "A level that stays where it is changes nothing");
	}

	[TestMethod]
	public async Task ALevelThatStaysWhereItIsWritesNothing()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string text = File.ReadAllText(project.FilePath);

		Project same = await _list.MoveAsync(project, Find(project, "Moss Garden"), 0);

		Assert.AreSame(project, same);
		Assert.AreEqual(text, File.ReadAllText(project.FilePath));
		Assert.IsNotNull(fixture);
	}

	[TestMethod]
	public async Task ALevelThatTheProjectDoesNotListCannotBeMovedOrRemoved()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		var unlisted = new ProjectLevel("Ghost", fixture.Absolute("Levels/Ghost"), null, IsExternal: false);

		LevelOperationException move = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _list.MoveAsync(project, unlisted, 0));
		LevelOperationException remove = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _list.RemoveAsync(project, unlisted, deleteFiles: false));

		Assert.AreEqual(LevelProblem.NotListed, move.Problem);
		Assert.AreEqual(LevelProblem.NotListed, remove.Problem);
	}

	[TestMethod]
	public async Task RemovingALevelFromTheListLeavesItsFolder()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		LevelRemovalResult result = await _list.RemoveAsync(project, Find(project, "Moss Garden"), deleteFiles: false);

		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Harbor Vault" }, Names(result.Project));
		Assert.IsFalse(result.FolderRecycled);
		Assert.AreEqual(0, _recycler.Recycled.Count);
		Assert.IsTrue(Directory.Exists(fixture.Absolute("Levels/Moss Garden")));
		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Harbor Vault" }, Names(result.Project, new ProjectFileReader(EngineCatalog.BuiltIn)));
	}

	[TestMethod]
	public async Task RemovingALevelInsideTheLevelsFolderCanMoveItsFolderIntoTheRecycleBin()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		LevelRemovalResult result = await _list.RemoveAsync(project, Find(project, "Moss Garden"), deleteFiles: true);

		Assert.IsTrue(result.FolderRecycled);
		CollectionAssert.AreEqual(new[] { fixture.Absolute("Levels/Moss Garden") }, _recycler.Recycled);
		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Harbor Vault" }, Names(result.Project));
	}

	[TestMethod]
	public async Task TheFolderOfAnExternalLevelIsNeverDeleted()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		ProjectLevel external = Find(project, "Harbor Vault");

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _list.RemoveAsync(project, external, deleteFiles: true));

		Assert.AreEqual(LevelProblem.ExternalFolder, exception.Problem);
		Assert.AreEqual(0, _recycler.Recycled.Count);
		Assert.AreEqual(3, new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document.Levels.Count);

		LevelRemovalResult listOnly = await _list.RemoveAsync(project, external, deleteFiles: false);

		Assert.IsFalse(listOnly.FolderRecycled);
		Assert.IsTrue(Directory.Exists(Path.Combine(fixture.Parent, "External Levels", "Harbor Vault")));
	}

	[TestMethod]
	public async Task AnExternalLevelThatTheCallerCallsInternalIsStillNeverDeleted()
	{
		(_, Project project) = CreateProject();
		ProjectLevel external = Find(project, "Harbor Vault") with { IsExternal = false };

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _list.RemoveAsync(project, external, deleteFiles: true));

		Assert.AreEqual(LevelProblem.ExternalFolder, exception.Problem);
		Assert.AreEqual(0, _recycler.Recycled.Count);
	}

	[TestMethod]
	public async Task ACancelAfterTheFolderIsRecycledStillRemovesTheLevelFromTheList()
	{
		(_, Project project) = CreateProject();
		using var cancellation = new CancellationTokenSource();

		_recycler.OnRecycled = cancellation.Cancel;

		LevelRemovalResult result = await _list.RemoveAsync(project, Find(project, "Moss Garden"), deleteFiles: true, cancellation.Token);

		Assert.IsTrue(result.FolderRecycled);
		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Harbor Vault" }, Names(result.Project, new ProjectFileReader(EngineCatalog.BuiltIn)));
	}

	[TestMethod]
	public async Task ALevelWhoseFolderCannotBeRecycledStaysInTheList()
	{
		(_, Project project) = CreateProject();

		_recycler.Fail = true;

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _list.RemoveAsync(project, Find(project, "Moss Garden"), deleteFiles: true));

		Assert.AreEqual(LevelProblem.FolderLocked, exception.Problem);
		Assert.AreEqual(3, new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document.Levels.Count);
	}

	[TestMethod]
	public async Task ALevelWhoseFolderIsGoneIsRemovedWithoutTouchingTheRecycleBin()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		Directory.Delete(fixture.Absolute("Levels/Moss Garden"), recursive: true);

		LevelRemovalResult result = await _list.RemoveAsync(project, Find(project, "Moss Garden"), deleteFiles: true);

		Assert.IsFalse(result.FolderRecycled);
		Assert.AreEqual(0, _recycler.Recycled.Count);
		Assert.AreEqual(2, result.Project.Document.Levels.Count);
	}

	[TestMethod]
	public async Task TheMainFileOfALevelIsAFileOfItsFolderOrTheLatestOne()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		ProjectLevel level = Find(project, "Salt Cellar");

		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Second.prj2"));

		string levelFile = File.ReadAllText(fixture.Absolute("Levels/Salt Cellar/project.trlvl"));
		LevelFileChange chosen = await _list.SetMainFileAsync(project, level, "Second.prj2");

		Assert.AreEqual("Second.prj2", chosen.Level.StartupFile);
		Assert.AreEqual("Second.prj2", chosen.Project.Document.Levels[1].StartupFile);
		Assert.AreEqual("Second.prj2", new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document.Levels[1].StartupFile);

		LevelFileChange latest = await _list.SetMainFileAsync(chosen.Project, chosen.Level, null);

		Assert.IsNull(latest.Level.StartupFile);
		Assert.IsNull(latest.Project.Document.Levels[1].StartupFile);
		Assert.AreEqual(levelFile, File.ReadAllText(fixture.Absolute("Levels/Salt Cellar/project.trlvl")), "The level file of an older release is left alone");
	}

	[TestMethod]
	public async Task ABackupCanBeTheMainFile()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Salt Cellar 2024-05-06 10-30.backup.prj2"));

		LevelFileChange chosen = await _list.SetMainFileAsync(project, Find(project, "Salt Cellar"), "Salt Cellar 2024-05-06 10-30.backup.prj2");

		Assert.AreEqual("Salt Cellar 2024-05-06 10-30.backup.prj2", chosen.Level.StartupFile);
	}

	[TestMethod]
	[DataRow("Missing.prj2")]
	[DataRow("project.trlvl")]
	[DataRow("..\\Moss Garden\\Moss Garden.prj2")]
	public async Task OnlyAPrj2FileOfTheLevelFolderCanBeTheMainFile(string fileName)
	{
		(_, Project project) = CreateProject();

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _list.SetMainFileAsync(project, Find(project, "Salt Cellar"), fileName));

		Assert.AreEqual(LevelProblem.FileNotInLevel, exception.Problem);
	}

	[TestMethod]
	[DataRow("Levels/Moss Garden", "The same folder")]
	[DataRow("Levels/Moss Garden/Inside", "A folder in it")]
	public async Task AFolderThatAnotherLevelIsInToo_IsNotDeleted(string folderOfTheOther, string message)
	{
		(FixtureProject fixture, Project project) = CreateProject();

		_ = Prj2Fixtures.Write(fixture.Absolute(folderOfTheOther + "/Pepper.prj2"));
		project = await AddAsync(project, new LevelEntry("Pepper", folderOfTheOther, "Pepper.prj2"));

		string[] before = Scenarios.Snapshot(fixture.Absolute("Levels"));

		Assert.AreEqual(new LevelRemovalPlan(LevelFolderFate.Shared, "Pepper") { ComesBack = folderOfTheOther != "Levels/Moss Garden" }, LevelRemovalPlan.For(project, Find(project, "Moss Garden")), message);

		LevelOperationException refused = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _list.RemoveAsync(project, Find(project, "Moss Garden"), deleteFiles: true));

		Assert.AreEqual((LevelProblem.FolderShared, "Pepper"), (refused.Problem, refused.Detail));

		// Of two levels in one folder the one that was meant leaves the list.
		LevelRemovalResult result = await _list.RemoveAsync(project, Find(project, "Pepper"), deleteFiles: false);

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault" }, Names(result.Project));
		Assert.AreEqual(0, _recycler.Recycled.Count);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(fixture.Absolute("Levels")));
		Assert.AreEqual(LevelFolderFate.Recycled, LevelRemovalPlan.For(result.Project, Find(result.Project, "Moss Garden")).Folder);
		Assert.AreEqual(LevelFolderFate.External, LevelRemovalPlan.For(project, Find(project, "Harbor Vault")).Folder);
	}

	[TestMethod]
	public async Task ALevelThatLeftTheListIsNotTakenForTheOtherOneOfItsFolder()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		project = await AddAsync(project, new LevelEntry("Pepper", "Levels/Moss Garden", null));

		ProjectLevel pepper = Find(project, "Pepper");
		LevelRemovalResult first = await _list.RemoveAsync(project, pepper, deleteFiles: false);

		Assert.AreEqual((LevelFolderFate.Shared, "Moss Garden"), (LevelRemovalPlan.For(first.Project, pepper).Folder, LevelRemovalPlan.For(first.Project, pepper).OtherLevel));

		foreach (bool deleteFiles in new[] { true, false })
		{
			LevelOperationException refused = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _list.RemoveAsync(first.Project, pepper, deleteFiles));

			Assert.AreEqual(LevelProblem.NotListed, refused.Problem);
		}

		Assert.AreEqual(LevelProblem.NotListed, (await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _list.MoveAsync(first.Project, pepper, 2))).Problem);
		Assert.AreEqual(0, _recycler.Recycled.Count);
		Assert.IsTrue(Directory.Exists(fixture.Absolute("Levels/Moss Garden")));
		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault" }, Names(first.Project));
	}

	private static async Task<Project> AddAsync(Project project, LevelEntry entry)
	{
		ProjectDocument document = project.Document with { Levels = [.. project.Document.Levels, entry] };

		await new ProjectFileWriter().WriteAsync(project.FilePath, document);

		return project.WithDocument(document);
	}

	[TestMethod]
	public async Task TheFilesOfALevelAreListedWithoutBackupsUnlessAskedFor()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Beta.prj2"));
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Beta 2024-05-06 10-30.backup.prj2"));
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Gamma.backup.prj2"));

		ProjectLevel level = Find(project, "Salt Cellar");

		CollectionAssert.AreEqual(new[] { "Beta.prj2", "Salt Cellar.prj2" }, LevelFiles.List(level).ToArray());
		CollectionAssert.AreEqual(new[] { "Beta 2024-05-06 10-30.backup.prj2", "Beta.prj2", "Gamma.backup.prj2", "Salt Cellar.prj2" }, LevelFiles.List(level, includeBackups: true).ToArray());
		await Task.CompletedTask;
	}

	[TestMethod]
	public void AFileOfALevelIsFoundByItsNameInAnyCaseOrItsFullPath_ButNotOutsideItsFolder()
	{
		DirectoryInfo levels = Directory.CreateTempSubdirectory("LevelFilesFind");

		try
		{
			string folder = Directory.CreateDirectory(Path.Combine(levels.FullName, "Salt Cellar")).FullName;
			string other = Directory.CreateDirectory(Path.Combine(levels.FullName, "Moss Garden")).FullName;

			File.WriteAllText(Path.Combine(folder, "Salt Cellar.prj2"), string.Empty);
			File.WriteAllText(Path.Combine(folder, "Beta 2024-05-06 10-30.backup.prj2"), string.Empty);
			File.WriteAllText(Path.Combine(folder, "Notes.txt"), "notes");
			File.WriteAllText(Path.Combine(other, "Moss Garden.prj2"), string.Empty);

			var level = new ProjectLevel("Salt Cellar", folder, null, IsExternal: false);

			Assert.AreEqual("Salt Cellar.prj2", LevelFiles.Find(level, " salt cellar.PRJ2 "));
			Assert.AreEqual("Salt Cellar.prj2", LevelFiles.Find(level, Path.Combine(folder, "Salt Cellar.prj2")));
			Assert.AreEqual("Beta 2024-05-06 10-30.backup.prj2", LevelFiles.Find(level, "beta 2024-05-06 10-30.backup.prj2"), "A backup is a file of the level too.");
			Assert.IsNull(LevelFiles.Find(level, "Missing.prj2"));
			Assert.IsNull(LevelFiles.Find(level, "Notes.txt"));
			Assert.IsNull(LevelFiles.Find(level, Path.Combine("..", "Moss Garden", "Moss Garden.prj2")));
			Assert.IsNull(LevelFiles.Find(level, Path.Combine(other, "Moss Garden.prj2")));
		}
		finally
		{
			levels.Delete(recursive: true);
		}
	}

	[TestMethod]
	public void TheLatestFileIsTheOneChangedLastAndNeverABackup()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string older = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Older.prj2"));
		string newer = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Newer.prj2"));
		string backup = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Newest.backup.prj2"));

		File.SetLastWriteTimeUtc(fixture.Absolute("Levels/Salt Cellar/Salt Cellar.prj2"), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
		File.SetLastWriteTimeUtc(older, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));
		File.SetLastWriteTimeUtc(newer, new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc));
		File.SetLastWriteTimeUtc(backup, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));

		ProjectLevel level = Find(project, "Salt Cellar");

		Assert.AreEqual("Newer.prj2", LevelFiles.FindLatest(level));
		Assert.AreEqual(Path.Combine(level.Directory, "Newer.prj2"), LevelFiles.ResolveMain(level), "A level that names no file opens the latest one");
		Assert.AreEqual(Path.Combine(Find(project, "Moss Garden").Directory, "Moss Garden.prj2"), LevelFiles.ResolveMain(Find(project, "Moss Garden")), "A level that names a file opens it");
	}

	[TestMethod]
	public void WhenTheBackupsAreHiddenTheSelectionFallsBackToTheFirstFile()
	{
		string[] shown = ["Alpha.prj2", "Beta.prj2"];

		Assert.AreEqual("Beta.prj2", LevelFiles.SelectionWithoutBackups(shown, "beta.PRJ2"));
		Assert.AreEqual("Alpha.prj2", LevelFiles.SelectionWithoutBackups(shown, "Beta 2024-05-06 10-30.backup.prj2"));
		Assert.AreEqual("Alpha.prj2", LevelFiles.SelectionWithoutBackups(shown, null));
		Assert.IsNull(LevelFiles.SelectionWithoutBackups([], "x.prj2"));
	}

	[TestMethod]
	public void ALevelIsCheckedForItsFolderItsFilesAndItsMainFile()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		Assert.AreEqual(LevelHealth.Ok, LevelChecks.Check(Find(project, "Moss Garden")));
		Assert.AreEqual(LevelHealth.Ok, LevelChecks.Check(Find(project, "Salt Cellar")), "A level that names no file has one");

		File.Delete(fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2"));

		Assert.AreEqual(LevelHealth.StartupFileMissing, LevelChecks.Check(Find(project, "Moss Garden")));

		File.Delete(fixture.Absolute("Levels/Salt Cellar/Salt Cellar.prj2"));
		_ = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Only.backup.prj2"));

		Assert.AreEqual(LevelHealth.NoLevelFile, LevelChecks.Check(Find(project, "Salt Cellar")), "Backups are not files of the level");

		Directory.Delete(fixture.Absolute("Levels/Salt Cellar"), recursive: true);

		Assert.AreEqual(LevelHealth.FolderMissing, LevelChecks.Check(project.ListLevels().Single(static level => level.Name == "Salt Cellar")));
	}

	[TestMethod]
	public void ALevelThatFailsTheCheckStaysInTheListOfTheProject()
	{
		// The legacy list dropped such a level from the project file; the new list keeps it and marks it.
		(FixtureProject fixture, Project project) = CreateProject();

		Directory.Delete(fixture.Absolute("Levels/Moss Garden"), recursive: true);

		ProjectLevel level = Find(project, "Moss Garden");

		Assert.AreEqual(LevelHealth.FolderMissing, LevelChecks.Check(level));
		Assert.AreEqual(3, project.ListLevels().Count);
	}

	private sealed class RecordingRecycler : IFolderRecycler
	{
		public List<string> Recycled { get; } = [];

		public bool Fail { get; set; }

		public Action? OnRecycled { get; set; }

		public void Recycle(string folder)
		{
			if (Fail)
				throw new IOException("A file is in use.");

			Recycled.Add(folder);
			Directory.Delete(folder, recursive: true);
			OnRecycled?.Invoke();
		}

		public void RecycleFile(string file)
		{
			if (Fail)
				throw new IOException("A file is in use.");

			Recycled.Add(file);
			File.Delete(file);
		}
	}
}
