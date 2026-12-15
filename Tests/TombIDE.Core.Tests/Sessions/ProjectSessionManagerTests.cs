using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Sessions;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Sessions;

/// <summary>
/// The sessions of the open projects (plan step 4.4): opening with the lock, several projects at once, a project that is open already, a moved or missing project, and a
/// project that another process has.
/// </summary>
[TestClass]
public class ProjectSessionManagerTests
{
	private readonly ProjectLockService _locks = new();

	private FixtureWorkspace _workspace = null!;
	private ProjectDocumentWriter _documents = null!;
	private ProjectSessionManager _manager = null!;

	[TestInitialize]
	public void CreateManager()
	{
		_workspace = new FixtureWorkspace();
		_documents = new ProjectDocumentWriter(EngineCatalog.BuiltIn);
		_manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), _locks, _documents);
	}

	[TestCleanup]
	public void DeleteManager()
	{
		_manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
		_workspace.Dispose();
	}

	private FixtureProject CreateFixture(string engineId = EngineIds.Trle, string name = FixtureProjects.DefaultName)
		=> _workspace.CreateProject(engineId, name: name);

	private async Task<ProjectSession> OpenAsync(FixtureProject fixture)
	{
		SessionOpenResult result = await _manager.OpenAsync(fixture.TrprojPath);

		Assert.AreEqual(SessionOpenStatus.Opened, result.Status);

		return result.Session ?? throw new AssertFailedException("No session.");
	}

	private static string LockFileOf(ProjectSession session)
		=> ProjectLockService.LockFileOf(session.Project.Root);

	[TestMethod]
	public async Task OpeningAProjectMigratesItLocksItsFolderAndListsTheSession()
	{
		FixtureProject fixture = CreateFixture();

		SessionOpenResult result = await _manager.OpenAsync(fixture.TrprojPath);

		Assert.AreEqual(SessionOpenStatus.Opened, result.Status);
		Assert.IsNotNull(result.Session);
		Assert.IsNotNull(result.Session.Migration, "A project of the XML format is migrated, and the session says so.");
		Assert.IsNull(result.Session.OpenProblem);
		Assert.IsTrue(result.Session.IsLocked);
		Assert.IsTrue(File.Exists(LockFileOf(result.Session)));
		CollectionAssert.AreEqual(new[] { result.Session }, _manager.Sessions.ToArray());
		Assert.AreEqual(result.Session.Project.FilePath, result.ProjectFile);
	}

	[TestMethod]
	public async Task AProjectThatIsOpenIsFoundAgainByItsFileOrByAnotherFileOfItsFolder()
	{
		ProjectSession session = await OpenAsync(CreateFixture());

		SessionOpenResult byFile = await _manager.OpenAsync(session.Project.FilePath);
		SessionOpenResult byFolder = await _manager.OpenAsync(Path.Combine(session.Project.Root, "Other.trproj"));

		Assert.AreEqual(SessionOpenStatus.AlreadyOpen, byFile.Status);
		Assert.AreSame(session, byFile.Session);
		Assert.AreEqual(SessionOpenStatus.AlreadyOpen, byFolder.Status);
		Assert.AreSame(session, byFolder.Session);
		Assert.AreEqual(1, _manager.Sessions.Count);
		Assert.AreSame(session, _manager.Find(session.Project.FilePath.ToUpperInvariant()));
	}

	[TestMethod]
	public async Task TwoOpensOfOneProjectAtTheSameTimeMakeOneSession()
	{
		FixtureProject fixture = CreateFixture();

		SessionOpenResult[] results = await Task.WhenAll(_manager.OpenAsync(fixture.TrprojPath), _manager.OpenAsync(fixture.TrprojPath));

		Assert.AreEqual(1, results.Count(static result => result.Status == SessionOpenStatus.Opened));
		Assert.AreEqual(1, results.Count(static result => result.Status == SessionOpenStatus.AlreadyOpen));
		Assert.AreEqual(1, _manager.Sessions.Count);
	}

	[TestMethod]
	public async Task SeveralProjectsAreOpenAtOnceInTheOrderTheyWereOpened()
	{
		ProjectSession first = await OpenAsync(CreateFixture(EngineIds.Trle, "First Project"));
		ProjectSession second = await OpenAsync(CreateFixture(EngineIds.Ten, "Second Project"));
		ProjectSession third = await OpenAsync(CreateFixture(EngineIds.Trng, "Third Project"));

		CollectionAssert.AreEqual(new[] { first, second, third }, _manager.Sessions.ToArray());
		Assert.AreNotEqual(first.Id, second.Id);

		await _manager.CloseAsync(second);

		CollectionAssert.AreEqual(new[] { first, third }, _manager.Sessions.ToArray());
		Assert.IsTrue(second.IsClosed);
		Assert.IsFalse(File.Exists(LockFileOf(second)), "Closing a session releases its lock.");
		Assert.IsTrue(first.IsLocked);
		Assert.IsTrue(third.IsLocked);
	}

	[TestMethod]
	public async Task TheEventsTellWhichSessionWasOpenedAndClosed()
	{
		var changes = new List<(SessionsChange Change, ProjectSession Session)>();

		_manager.SessionsChanged += (_, e) => changes.Add((e.Change, e.Session));

		ProjectSession session = await OpenAsync(CreateFixture());

		await _manager.CloseAsync(session);
		await _manager.CloseAsync(session);

		CollectionAssert.AreEqual(new[] { SessionsChange.Opened, SessionsChange.Closed }, changes.Select(static change => change.Change).ToArray(), "A second close changes nothing.");
		Assert.IsTrue(changes.All(change => change.Session == session));
	}

	[TestMethod]
	public async Task AProjectThatAnotherProcessHasIsRefusedBeforeAnythingIsWritten()
	{
		FixtureProject fixture = CreateFixture();
		string[] before = [.. Directory.EnumerateFiles(fixture.Root, "*", SearchOption.AllDirectories).Where(static file => !file.EndsWith("project.lock", StringComparison.Ordinal))];

		// Another process is another handle on the lock file; the share violation is the same.
		using ProjectLock other = _locks.TryAcquire(fixture.Root).Lock ?? throw new AssertFailedException("The lock was not acquired.");

		SessionOpenResult result = await _manager.OpenAsync(fixture.TrprojPath);

		Assert.AreEqual(SessionOpenStatus.LockedByAnotherProcess, result.Status);
		Assert.IsNull(result.Session);
		Assert.IsNotNull(result.Holder);
		Assert.AreEqual(0, _manager.Sessions.Count);
		CollectionAssert.AreEquivalent(before, Directory.EnumerateFiles(fixture.Root, "*", SearchOption.AllDirectories).Where(static file => !file.EndsWith("project.lock", StringComparison.Ordinal)).ToArray(), "No migration ran and no backup was made.");
	}

	[TestMethod]
	public async Task AProjectThatCannotBeLockedOpensWithoutTheLock()
	{
		FixtureProject fixture = CreateFixture();

		File.WriteAllText(Path.Combine(fixture.Root, ".tide"), "not a folder");

		ProjectSession session = await OpenAsync(fixture);

		Assert.IsFalse(session.IsLocked);
	}

	[TestMethod]
	public async Task AFileThatIsNotThereIsMissingAndTellsWhereToLook()
	{
		FixtureProject fixture = CreateFixture();
		string missing = Path.Combine(fixture.Root, "Gone", "Game.trproj");

		SessionOpenResult result = await _manager.OpenAsync(missing);

		Assert.AreEqual(SessionOpenStatus.FileMissing, result.Status);
		Assert.AreEqual(fixture.Root, result.NearestExistingFolder);
		Assert.IsFalse(result.FolderExists);
		Assert.AreEqual(0, _manager.Sessions.Count);
	}

	[TestMethod]
	public async Task AFileThatIsNotAProjectIsUnreadableAndLeavesNoLockBehind()
	{
		FixtureProject fixture = CreateFixture();
		string broken = Path.Combine(fixture.Root, "Broken.trproj");

		File.WriteAllText(broken, "this is not a project");

		SessionOpenResult result = await _manager.OpenAsync(broken);

		Assert.AreEqual(SessionOpenStatus.Unreadable, result.Status);
		Assert.IsNotNull(result.FileError);
		Assert.AreEqual(ProjectLockStatus.Acquired, _locks.TryAcquire(fixture.Root).Status, "The lock of the failed open was released.");
	}

	[TestMethod]
	public async Task AMovedProjectIsFoundThroughTheFolderThatTheUserPicked()
	{
		FixtureProject fixture = CreateFixture();
		ProjectSession session = await OpenAsync(fixture);
		string oldFile = session.Project.FilePath;

		await _manager.CloseAsync(session);

		string movedRoot = Path.Combine(_workspace.Root, "Moved Place");

		Directory.Move(fixture.Root, movedRoot);

		SessionOpenResult missing = await _manager.OpenAsync(oldFile);

		Assert.AreEqual(SessionOpenStatus.FileMissing, missing.Status);

		SessionOpenResult relocated = await _manager.RelocateAsync(oldFile, movedRoot);

		Assert.AreEqual(SessionOpenStatus.Opened, relocated.Status);
		Assert.AreEqual(Path.Combine(movedRoot, Path.GetFileName(oldFile)), relocated.ProjectFile);
		Assert.AreEqual(1, _manager.Sessions.Count);
	}

	[TestMethod]
	public async Task AFolderWithoutAProjectFileIsNotTheNewPlaceOfAProject()
	{
		string empty = Directory.CreateDirectory(Path.Combine(_workspace.Root, "Empty")).FullName;

		SessionOpenResult result = await _manager.RelocateAsync(Path.Combine(_workspace.Root, "Gone", "Game.trproj"), empty);

		Assert.AreEqual(SessionOpenStatus.NotFoundInFolder, result.Status);
		Assert.AreEqual(0, result.Candidates.Count);
	}

	[TestMethod]
	public async Task AProjectWithAProblemOpensAllTheSame()
	{
		FixtureProject fixture = CreateFixture();
		ProjectOpenResult probe = await new ProjectOpener(EngineCatalog.BuiltIn).OpenAsync(fixture.TrprojPath);
		string levels = probe.Project?.LevelsDirectory ?? throw new AssertFailedException("The project did not open.");

		// A levels folder that is gone: the user can still open the project to put the folder right (the path rebinding).
		Directory.Delete(levels, recursive: true);

		SessionOpenResult result = await _manager.OpenAsync(probe.Project.FilePath);

		Assert.AreEqual(SessionOpenStatus.Opened, result.Status);
		Assert.AreEqual(ProjectProblem.LevelsFolderMissing, result.Session?.OpenProblem);
	}

	[TestMethod]
	public async Task AChangeOfTheDocumentThroughTheSessionUpdatesItsProject()
	{
		ProjectSession session = await OpenAsync(CreateFixture());
		int raised = 0;

		session.Changed += (_, _) => raised++;

		ProjectDocument written = await session.UpdateDocumentAsync(document => document with { Name = "Changed Name" });

		Assert.AreEqual("Changed Name", written.Name);
		Assert.AreEqual("Changed Name", session.Project.Name);
		Assert.AreEqual("Changed Name", session.DisplayName);
		Assert.AreEqual(1, raised);
	}

	[TestMethod]
	public async Task AServiceThatWritesThroughTheSharedWriterUpdatesTheSessionWithoutBeingTold()
	{
		ProjectSession session = await OpenAsync(CreateFixture());
		Project before = session.Project;
		var creator = new LevelCreator(_documents);

		_ = await creator.CreateAsync(before, new NewLevelRequest { Name = "Made By Service", DataFileName = "made_by_service" });

		CollectionAssert.Contains(session.Project.Document.Levels.Select(static level => level.Name).ToArray(), "Made By Service");
		Assert.AreEqual(before.Document.Levels.Count + 1, session.Project.Document.Levels.Count);
	}

	[TestMethod]
	public async Task RenamingTheProjectFolderMovesTheLockWithIt()
	{
		ProjectSession session = await OpenAsync(CreateFixture(name: "Before Rename"));
		string oldRoot = session.Project.Root;

		ProjectRenameResult result = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: true);

		Assert.IsTrue(result.FolderRenamed);
		Assert.AreEqual("After Rename", session.Project.Name);
		Assert.AreNotEqual(oldRoot, session.Project.Root);
		Assert.IsTrue(session.IsLocked);
		Assert.IsTrue(File.Exists(ProjectLockService.LockFileOf(session.Project.Root)));
		Assert.IsFalse(Directory.Exists(oldRoot));
		Assert.AreSame(session, _manager.Find(session.Project.FilePath));
	}

	[TestMethod]
	public async Task AChangeThatWaitedForARenameIsWrittenToTheRenamedProjectFile()
	{
		ProjectSession session = await OpenAsync(CreateFixture(name: "Before Wait"));
		string oldFile = session.Project.FilePath;
		var renamer = new HeldRenamer(new ProjectRenamer());

		Task<ProjectRenameResult> rename = session.RenameAsync(renamer, "After Wait", renameFolder: true);

		await renamer.Started.Task;

		// The change asks while the rename has the project file: it waits for the turn, which the rename hands over after it moved the file.
		Task<ProjectDocument> change = session.UpdateDocumentAsync(static document => document with { DefaultLanguage = "Waited" });
		Task<ProjectDiskCheck> check = session.CheckDiskAsync();

		renamer.Release.SetResult();

		ProjectRenameResult result = await rename;
		ProjectDocument written = await change;

		Assert.AreEqual("After Wait", written.Name, "The change is applied to the renamed document.");
		Assert.AreEqual("Waited", session.Project.Document.DefaultLanguage);
		Assert.AreNotEqual(ProjectDiskStatus.Missing, (await check).Status, "The comparison reads the renamed file, not the old path.");
		Assert.IsFalse(File.Exists(oldFile), "No project file is written at the old path.");
		Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(oldFile)), "The old folder is not made again.");
		StringAssert.Contains(File.ReadAllText(result.Project.FilePath), "Waited");
	}

	// Renames when the test lets it, so that other operations can ask for the turn while the rename has it.
	private sealed class HeldRenamer(IProjectRenamer inner) : IProjectRenamer
	{
		public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public async Task<ProjectRenameResult> RenameAsync(Project project, string newName, bool renameFolder, CancellationToken cancellationToken = default)
		{
			Started.SetResult();

			await Release.Task;

			return await inner.RenameAsync(project, newName, renameFolder, cancellationToken);
		}
	}

	[TestMethod]
	public async Task ARenameThatIsRefusedKeepsTheLockWhereItWas()
	{
		FixtureProject fixture = CreateFixture(name: "Keeps Lock");
		ProjectSession session = await OpenAsync(fixture);

		// A folder with the new name is there already, so the folder cannot be renamed.
		_ = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(session.Project.Root) ?? string.Empty, "Taken Name"));

		await Assert.ThrowsExceptionAsync<ProjectChangeException>(() => session.RenameAsync(new ProjectRenamer(), "Taken Name", renameFolder: true));

		Assert.IsTrue(session.IsLocked);
		Assert.IsTrue(File.Exists(ProjectLockService.LockFileOf(session.Project.Root)));
		Assert.AreEqual("Keeps Lock", session.Project.Name);
	}

	[TestMethod]
	public async Task AClosedSessionRefusesChanges()
	{
		ProjectSession session = await OpenAsync(CreateFixture());

		await _manager.CloseAsync(session);

		await Assert.ThrowsExceptionAsync<ObjectDisposedException>(() => session.UpdateDocumentAsync(static document => document));
	}

	[TestMethod]
	public async Task DisposingTheManagerClosesEverySession()
	{
		ProjectSession first = await OpenAsync(CreateFixture(EngineIds.Trle, "One"));
		ProjectSession second = await OpenAsync(CreateFixture(EngineIds.Ten, "Two"));

		await _manager.DisposeAsync();

		Assert.IsTrue(first.IsClosed);
		Assert.IsTrue(second.IsClosed);
		Assert.AreEqual(0, _manager.Sessions.Count);
		Assert.IsFalse(File.Exists(LockFileOf(first)));
	}
}
