using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Sessions;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// The Level Manager services write through the project of the session (plan step 6.1, the rule of the phase 5 checkpoint): a service that is given a function for the project as it is now writes to
/// the project file where it is when the write has its turn, so a rename of the project that ran after the service looked at the project does not send the write to the old file.
/// </summary>
[TestClass]
public class LevelServicesFollowRenameTests
{
	private readonly ProjectDocumentWriter _documents = new(EngineCatalog.BuiltIn);

	private FixtureWorkspace _workspace = null!;
	private ProjectSessionManager _manager = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), new ProjectLockService(), _documents);
	}

	[TestCleanup]
	public void Delete()
	{
		_manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
		_workspace.Dispose();
	}

	private async Task<ProjectSession> OpenAsync(string name)
	{
		SessionOpenResult opened = await _manager.OpenAsync(_workspace.CreateProject(EngineIds.Trle, name: name).TrprojPath);

		return opened.Session ?? throw new AssertFailedException("The project did not open: " + opened.Status);
	}

	[TestMethod]
	public async Task AMoveThatLookedAtTheProjectBeforeARenameIsWrittenToTheRenamedFile()
	{
		ProjectSession session = await OpenAsync("Before Rename");
		Project stale = session.Project;
		ProjectLevel level = stale.ListLevels()[1];

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: false);

		string oldFile = stale.FilePath;
		string newFile = session.Project.FilePath;
		int calls = 0;
		var list = new LevelListService(new FakeRecycler(), _documents);

		// The first look is the stale project (the one that the caller had when it started); the write asks again.
		Project moved = await list.MoveAsync(() => calls++ == 0 ? stale : session.Project, level, 0);

		Assert.AreNotEqual(oldFile, newFile);
		Assert.IsFalse(File.Exists(oldFile), "The write did not bring the old project file back.");
		Assert.AreEqual(newFile, moved.FilePath);
		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Moss Garden", "Harbor Vault" }, new ProjectFileReader(EngineCatalog.BuiltIn).Read(newFile).Document.Levels.Select(static entry => entry.Name).ToArray());
		CollectionAssert.AreEqual(new[] { "Salt Cellar", "Moss Garden", "Harbor Vault" }, session.Project.Document.Levels.Select(static entry => entry.Name).ToArray());
	}

	[TestMethod]
	public async Task TheChoiceOfAFileAndTheRemovalOfALevelFollowARenameToo()
	{
		ProjectSession session = await OpenAsync("Before Rename");
		Project stale = session.Project;
		ProjectLevel salt = stale.ListLevels()[1];
		ProjectLevel harbor = stale.ListLevels()[2];

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: false);

		string newFile = session.Project.FilePath;
		var list = new LevelListService(new FakeRecycler(), _documents);

		int calls = 0;

		_ = await list.SetMainFileAsync(() => calls++ == 0 ? stale : session.Project, salt, "Salt Cellar.prj2");

		calls = 0;

		_ = await list.RemoveAsync(() => calls++ == 0 ? stale : session.Project, harbor, deleteFiles: false);

		Assert.IsFalse(File.Exists(stale.FilePath));

		ProjectDocument written = new ProjectFileReader(EngineCatalog.BuiltIn).Read(newFile).Document;

		Assert.AreEqual("Salt Cellar.prj2", written.Levels.Single(static entry => entry.Name == "Salt Cellar").StartupFile);
		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar" }, written.Levels.Select(static entry => entry.Name).ToArray());
	}

	[TestMethod]
	public async Task ARenameOfALevelThatLookedAtTheProjectBeforeARenameOfTheProjectIsWrittenToTheRenamedFile()
	{
		ProjectSession session = await OpenAsync("Before Rename");
		Project stale = session.Project;
		ProjectLevel level = stale.ListLevels()[0];

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: false);

		string newFile = session.Project.FilePath;
		int calls = 0;

		LevelRenameResult renamed = await new LevelRenamer(_documents).RenameAsync(() => calls++ == 0 ? stale : session.Project, level, new LevelRenameRequest("Moss Terrace", RenameFolder: true, RenameScriptEntries: false));

		Assert.IsFalse(File.Exists(stale.FilePath), "The write did not bring the old project file back.");
		Assert.AreEqual(newFile, renamed.Project.FilePath);
		CollectionAssert.AreEqual(new[] { "Moss Terrace", "Salt Cellar", "Harbor Vault" }, new ProjectFileReader(EngineCatalog.BuiltIn).Read(newFile).Document.Levels.Select(static entry => entry.Name).ToArray());
		CollectionAssert.AreEqual(new[] { "Moss Terrace", "Salt Cellar", "Harbor Vault" }, session.Project.Document.Levels.Select(static entry => entry.Name).ToArray());
	}

	[TestMethod]
	public async Task ACreationAndAScanThatAreGivenTheProjectOfTheSessionWriteThroughIt()
	{
		ProjectSession session = await OpenAsync("Verdant Temple");
		var creator = new LevelCreator(_documents);

		LevelCreationResult created = await creator.CreateAsync(() => session.Project, new NewLevelRequest { Name = "Made By Service", DataFileName = "made_by_service" });

		Assert.AreEqual("Made By Service", session.Project.Document.Levels[^1].Name, "The session took the change without being told.");
		Assert.AreEqual(session.Project.FilePath, created.Project.FilePath);

		string folder = Path.Combine(session.Project.LevelsDirectory, "Scanned");

		_ = Directory.CreateDirectory(folder);
		_ = Prj2Fixtures.Write(Path.Combine(folder, "Scanned.prj2"));

		LevelScanResult scan = await new LevelFolderScanner(_documents).ScanAsync(() => session.Project);

		Assert.AreEqual(1, scan.AddedLevels.Count);
		Assert.AreEqual("Scanned", session.Project.Document.Levels[^1].Name);
	}
}
