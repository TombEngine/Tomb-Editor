using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Projects;

/// <summary>
/// Changing the script, levels or plugins folder of a project in place (plan step 3.3, [SHELL-PATH-REBIND]): the change is planned and checked first, then applied. The checks
/// are those of the legacy <c>SetScriptRootDirectory</c>, taken from the rules of the engine.
/// </summary>
[TestClass]
public class ProjectFolderServiceTests
{
	private readonly ProjectFolderService _service = new();

	private FixtureWorkspace _workspace = null!;

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private Project CreateProject(string engineId, FixtureOptions? options = null)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId, options);
		Project project = Documents.ProjectOf(fixture);

		// The project file is written, so that applying a change has a file to replace.
		new ProjectFileWriter().WriteAsync(project.FilePath, project.Document).GetAwaiter().GetResult();

		return project;
	}

	private static async Task<ProjectChangeException> ExpectAsync(Func<ProjectFolderChange> plan, ProjectChangeProblem problem)
	{
		await Task.CompletedTask;

		ProjectChangeException exception = Assert.ThrowsException<ProjectChangeException>(plan);

		Assert.AreEqual(problem, exception.Problem, exception.Message);

		return exception;
	}

	private string NewScriptFolder(string language = "English", bool mainScript = true, bool languageFile = true)
	{
		string folder = Path.GetFullPath(_workspace.PathOf("elsewhere/Scripts-" + Guid.NewGuid().ToString("N")[..6]));

		_ = Directory.CreateDirectory(folder);

		if (mainScript)
			FixtureProjects.WriteText(folder, "Script.txt");

		if (languageFile)
			FixtureProjects.WriteText(folder, language + ".txt");

		return folder;
	}

	[TestMethod]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Trng)]
	[DataRow(EngineIds.Tr2Main)]
	[DataRow(EngineIds.Tomb3)]
	public async Task TheScriptFolderOfAClassicEngineChangesInPlace(string engineId)
	{
		Project project = CreateProject(engineId);
		string folder = NewScriptFolder();

		ProjectFolderChange change = _service.PlanScriptFolder(project, folder);
		Project changed = await _service.ApplyAsync(project, change);

		Assert.AreEqual(ProjectFolderKind.Script, change.Kind);
		Assert.AreEqual(project.ScriptDirectory, change.OldFolder);
		Assert.AreEqual(folder, changed.ScriptDirectory);
		Assert.IsNull(changed.FindProblem());
		Assert.AreEqual(folder.Replace('\\', '/'), changed.Document.ScriptFolder, "A folder outside of the project is stored as an absolute path");
		Assert.AreEqual(changed.Document, new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document, "The project file has the change");
	}

	[TestMethod]
	public void AScriptFolderInsideTheProjectIsStoredRelative()
	{
		Project project = CreateProject(EngineIds.Trle);
		string folder = Path.Combine(project.Root, "Other Scripts");

		_ = Directory.CreateDirectory(folder);
		FixtureProjects.WriteText(folder, "Script.txt");
		FixtureProjects.WriteText(folder, "English.txt");

		Assert.AreEqual("Other Scripts", _service.PlanScriptFolder(project, folder).NewDocument.ScriptFolder);
	}

	[TestMethod]
	[DataRow(EngineIds.Ten)]
	[DataRow(EngineIds.Tr1x)]
	[DataRow(EngineIds.Tr2x)]
	[DataRow(EngineIds.Tr3x)]
	public async Task TheScriptFolderOfAnEngineThatFixesItCannotChange(string engineId)
	{
		Project project = CreateProject(engineId);

		_ = await ExpectAsync(() => _service.PlanScriptFolder(project, NewScriptFolder()), ProjectChangeProblem.ScriptFolderNotChangeable);
	}

	[TestMethod]
	public async Task ANewScriptFolderMustBeThere()
	{
		Project project = CreateProject(EngineIds.Trle);
		string missing = Path.GetFullPath(_workspace.PathOf("elsewhere/gone"));

		ProjectChangeException exception = await ExpectAsync(() => _service.PlanScriptFolder(project, missing), ProjectChangeProblem.FolderMissing);

		Assert.AreEqual(missing, exception.Detail);
	}

	[TestMethod]
	public async Task ANewScriptFolderMustHaveTheMainScript()
	{
		Project project = CreateProject(EngineIds.Trle);
		string folder = NewScriptFolder(mainScript: false);

		_ = await ExpectAsync(() => _service.PlanScriptFolder(project, folder), ProjectChangeProblem.MainScriptMissing);
	}

	[TestMethod]
	public async Task ANewScriptFolderMustHaveTheFileOfTheDefaultLanguage()
	{
		Project project = CreateProject(EngineIds.Trle);
		string folder = NewScriptFolder(languageFile: false);

		ProjectChangeException exception = await ExpectAsync(() => _service.PlanScriptFolder(project, folder), ProjectChangeProblem.LanguageFileMissing);

		Assert.AreEqual("English", exception.Detail);
	}

	[TestMethod]
	public async Task TheLanguageFileIsTheOneOfTheDefaultLanguageOfTheProject()
	{
		Project project = CreateProject(EngineIds.Trle);

		project = project.WithDocument(project.Document with { DefaultLanguage = "German", Languages = ["English", "German"] });

		string englishOnly = NewScriptFolder();
		string german = NewScriptFolder("German");

		_ = await ExpectAsync(() => _service.PlanScriptFolder(project, englishOnly), ProjectChangeProblem.LanguageFileMissing);
		Assert.AreEqual(german, _service.PlanScriptFolder(project, german).NewFolder);
	}

	[TestMethod]
	public async Task TheFolderThatTheProjectHasIsNoChange()
	{
		Project project = CreateProject(EngineIds.Trle);

		_ = await ExpectAsync(() => _service.PlanScriptFolder(project, project.ScriptDirectory + Path.DirectorySeparatorChar), ProjectChangeProblem.NothingToChange);
	}

	[TestMethod]
	public async Task TheLevelsLeaveTheListWhenTheirFolderIsNoLongerTheLevelsFolder()
	{
		Project project = CreateProject(EngineIds.Trle);
		string newLevels = Path.GetFullPath(_workspace.PathOf("elsewhere/New Levels"));

		_ = Directory.CreateDirectory(newLevels);

		ProjectFolderChange change = _service.PlanLevelsFolder(project, newLevels);

		CollectionAssert.AreEquivalent(new[] { "Moss Garden", "Salt Cellar" }, change.DroppedLevels.Select(static level => level.Name).ToArray());
		CollectionAssert.AreEqual(new[] { "Harbor Vault" }, change.NewDocument.Levels.Select(static level => level.Name).ToArray(), "An external level stays");

		Project changed = await _service.ApplyAsync(project, change);

		Assert.AreEqual(newLevels, changed.LevelsDirectory);
		Assert.AreEqual(newLevels.Replace('\\', '/'), changed.Document.LevelsFolder);
		Assert.IsTrue(Directory.Exists(project.Root + "\\Levels\\Moss Garden"), "No level folder is touched");
	}

	[TestMethod]
	public void ALevelThatIsInsideTheNewLevelsFolderToo_StaysInTheList()
	{
		Project project = CreateProject(EngineIds.Trle);

		// The new levels folder is the project folder: it holds the old levels folder and so all its levels.
		ProjectFolderChange change = _service.PlanLevelsFolder(project, project.Root);

		Assert.AreEqual(0, change.DroppedLevels.Count);
		Assert.AreEqual(".", change.NewDocument.LevelsFolder);
		Assert.AreEqual(3, change.NewDocument.Levels.Count);
	}

	[TestMethod]
	public async Task ALevelsFolderAboveTheProjectFolderIsRefused()
	{
		Project project = CreateProject(EngineIds.Trle);
		string parent = Path.GetDirectoryName(project.Root) ?? string.Empty;

		_ = await ExpectAsync(() => _service.PlanLevelsFolder(project, parent), ProjectChangeProblem.LevelsFolderHoldsProject);
		_ = await ExpectAsync(() => _service.PlanLevelsFolder(project, Path.GetPathRoot(project.Root) ?? string.Empty), ProjectChangeProblem.LevelsFolderHoldsProject);
	}

	[TestMethod]
	public async Task ALevelsFolderThatIsNotThereIsRefusedOrCreated()
	{
		Project project = CreateProject(EngineIds.Trle);
		string folder = Path.GetFullPath(_workspace.PathOf("elsewhere/Levels To Be"));

		_ = await ExpectAsync(() => _service.PlanLevelsFolder(project, folder), ProjectChangeProblem.FolderMissing);

		ProjectFolderChange change = _service.PlanLevelsFolder(project, folder, createIfMissing: true);

		Assert.IsTrue(change.CreatesFolder);
		Assert.IsFalse(Directory.Exists(folder), "Planning creates nothing");

		Project changed = await _service.ApplyAsync(project, change);

		Assert.IsTrue(Directory.Exists(folder));
		Assert.AreEqual(folder, changed.LevelsDirectory);
	}

	[TestMethod]
	public async Task ThePluginsFolderOfAnEngineWithPluginsChanges()
	{
		Project project = CreateProject(EngineIds.Trng);
		string folder = Path.GetFullPath(_workspace.PathOf("elsewhere/Plugins 2"));

		_ = Directory.CreateDirectory(folder);

		Project changed = await _service.ApplyAsync(project, _service.PlanPluginsFolder(project, folder));

		Assert.AreEqual(folder, changed.PluginsDirectory);
		Assert.AreEqual(folder.Replace('\\', '/'), changed.Document.PluginsFolder);

		// Back to the default folder: it is not stored.
		Project back = await _service.ApplyAsync(changed, _service.PlanPluginsFolder(changed, Path.Combine(project.Root, "Plugins")));

		Assert.IsNull(back.Document.PluginsFolder);
		Assert.AreEqual(Path.Combine(project.Root, "Plugins"), back.PluginsDirectory);
	}

	[TestMethod]
	public async Task AnEngineWithoutPluginsHasNoPluginsFolder()
	{
		Project project = CreateProject(EngineIds.Trle);

		_ = await ExpectAsync(() => _service.PlanPluginsFolder(project, _workspace.Root), ProjectChangeProblem.PluginsNotSupported);
	}

	[TestMethod]
	public void PlanningChangesNothing()
	{
		Project project = CreateProject(EngineIds.Trng);
		string[] before = Scenarios.Snapshot(project.Root);
		string text = File.ReadAllText(project.FilePath);

		_ = _service.PlanScriptFolder(project, NewScriptFolder());
		_ = _service.PlanLevelsFolder(project, Directory.CreateDirectory(Path.Combine(_workspace.Root, "Other Levels")).FullName);
		_ = _service.PlanPluginsFolder(project, _workspace.Root);

		CollectionAssert.AreEqual(before, Scenarios.Snapshot(project.Root));
		Assert.AreEqual(text, File.ReadAllText(project.FilePath));
	}
}
