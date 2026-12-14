using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Projects;

/// <summary>
/// Renaming a project (plan step 3.3). The cases of the rename of the removed WinForms TombIDE (pinned by its characterization tests, which are history now) hold: the folder moves with its
/// paths, an external level keeps its path, a rename without the folder changes the name only. The one flagged difference: the project file is named after the project and is
/// renamed with it, where the legacy file kept the name of the engine executable.
/// </summary>
[TestClass]
public class ProjectRenameTests
{
	private readonly ProjectRenamer _renamer = new();

	private FixtureWorkspace _workspace = null!;

	public static IEnumerable<object[]> EngineKeys
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private async Task<(FixtureProject Fixture, Project Project)> OpenAsync(string engineId)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId);
		ProjectOpenResult result = await new ProjectOpener(EngineCatalog.BuiltIn).OpenAsync(fixture.TrprojPath);

		return (fixture, result.Project ?? throw new InvalidOperationException("The fixture project did not open."));
	}

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public async Task RenamingTheProjectWithItsFolderRenamesTheFileAndKeepsTheLevels(string engineId)
	{
		(FixtureProject fixture, Project project) = await OpenAsync(engineId);
		string newRoot = Path.Combine(fixture.Parent, "Renamed Project");

		ProjectRenameResult result = await _renamer.RenameAsync(project, "Renamed Project", renameFolder: true);

		Assert.IsTrue(result.NameChanged);
		Assert.IsTrue(result.FolderRenamed);
		Assert.AreEqual("Renamed Project", result.Project.Name);
		Assert.AreEqual(newRoot, result.Project.Root);
		Assert.IsFalse(Directory.Exists(fixture.Root));
		Assert.AreEqual(Path.Combine(newRoot, "Renamed Project.trproj"), result.Project.FilePath);
		CollectionAssert.AreEqual(new[] { Path.Combine(newRoot, "Renamed Project.trproj") }, Directory.GetFiles(newRoot, "*.trproj"), "One project file, named after the project (the legacy file kept the executable name)");
		Assert.IsNull(result.OldFileLeftBehind);
		Assert.IsNull(result.Project.FindProblem());

		ProjectDocument reread = new ProjectFileReader(EngineCatalog.BuiltIn).Read(result.Project.FilePath).Document;

		Assert.AreEqual(result.Project.Document, reread);
		Assert.AreEqual("Renamed Project", reread.Name);
		Assert.AreEqual(3, result.Project.ListLevels().Count);
	}

	[TestMethod]
	public async Task TheMovedPathsOfARenamedProjectReadBackAndAnExternalLevelDoesNotMove()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trng);
		string newRoot = Path.Combine(fixture.Parent, "Renamed Project");

		ProjectRenameResult result = await _renamer.RenameAsync(project, "Renamed Project", renameFolder: true);

		Assert.AreEqual(Path.Combine(newRoot, "Levels"), result.Project.LevelsDirectory);
		Assert.AreEqual(Path.Combine(newRoot, "Script"), result.Project.ScriptDirectory);
		Assert.AreEqual(Path.Combine(newRoot, "Plugins"), result.Project.PluginsDirectory);

		// The external level is not in the project folder, so its path does not move.
		Assert.IsTrue(result.Project.ListLevels().Any(level => level.Directory == Path.Combine(fixture.Parent, "External Levels", "Harbor Vault")));
	}

	[TestMethod]
	public async Task RenamingTheProjectWithoutItsFolderRenamesTheNameAndTheFile()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);

		ProjectRenameResult result = await _renamer.RenameAsync(project, "Renamed Project", renameFolder: false);

		Assert.IsTrue(result.NameChanged);
		Assert.IsFalse(result.FolderRenamed);
		Assert.AreEqual(fixture.Root, result.Project.Root);
		Assert.AreEqual("Renamed Project", new ProjectFileReader(EngineCatalog.BuiltIn).Read(fixture.Absolute("Renamed Project.trproj")).Document.Name);
		Assert.IsFalse(File.Exists(fixture.Absolute("Fixture Project.trproj")), "The old project file is gone");
		Assert.AreEqual(1, Directory.GetFiles(fixture.Root, "*.trproj").Length);
	}

	[TestMethod]
	public async Task ANameThatIsUnchangedWithAFolderThatHasItChangesNothing()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);
		string[] before = Scenarios.Snapshot(fixture.Parent);

		ProjectRenameResult withoutFolder = await _renamer.RenameAsync(project, "Fixture Project", renameFolder: false);
		ProjectRenameResult withFolder = await _renamer.RenameAsync(project, "Fixture Project", renameFolder: true);

		Assert.IsFalse(withoutFolder.ChangesMade);
		Assert.IsFalse(withFolder.ChangesMade);
		Assert.AreSame(project, withFolder.Project);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(fixture.Parent));
	}

	[TestMethod]
	public async Task ANameThatIsUnchangedWithAFolderThatHasAnotherNameRenamesTheFolderOnly()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);
		ProjectRenameResult renamed = await _renamer.RenameAsync(project, "Renamed Project", renameFolder: false);

		ProjectRenameResult result = await _renamer.RenameAsync(renamed.Project, "Renamed Project", renameFolder: true);

		Assert.IsFalse(result.NameChanged);
		Assert.IsTrue(result.FolderRenamed);
		Assert.AreEqual(Path.Combine(fixture.Parent, "Renamed Project"), result.Project.Root);
		Assert.AreEqual(Path.Combine(fixture.Parent, "Renamed Project", "Renamed Project.trproj"), result.Project.FilePath);
		Assert.IsFalse(Directory.Exists(fixture.Root));
	}

	[TestMethod]
	public async Task AFolderThatAlreadyHasTheNewNameIsRefusedAndNothingChanges()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);
		string existing = Path.Combine(fixture.Parent, "Renamed Project");

		_ = Directory.CreateDirectory(existing);

		string[] before = Scenarios.Snapshot(fixture.Parent);

		ProjectChangeException exception = await Assert.ThrowsExceptionAsync<ProjectChangeException>(() => _renamer.RenameAsync(project, "Renamed Project", renameFolder: true));

		Assert.AreEqual(ProjectChangeProblem.FolderExists, exception.Problem);
		Assert.AreEqual(existing, exception.Detail);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(fixture.Parent));
	}

	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task AnotherProjectFileWithTheNewNameIsRefusedAndNothingChanges(bool renameFolder)
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);
		string other = Path.Combine(fixture.Root, "Renamed Project.trproj");

		File.WriteAllText(other, "another project");

		string[] before = Scenarios.Snapshot(fixture.Parent);

		ProjectChangeException exception = await Assert.ThrowsExceptionAsync<ProjectChangeException>(() => _renamer.RenameAsync(project, "Renamed Project", renameFolder));

		Assert.AreEqual(ProjectChangeProblem.FileExists, exception.Problem);
		Assert.AreEqual(other, exception.Detail);
		Assert.AreEqual("another project", File.ReadAllText(other));
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(fixture.Parent));
	}

	[TestMethod]
	public async Task AFolderThatOnlyDiffersInCaseIsTheSameFolderAndIsRenamed()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);

		ProjectRenameResult result = await _renamer.RenameAsync(project, "fixture project", renameFolder: true);

		Assert.IsTrue(result.FolderRenamed);
		Assert.AreEqual(Path.Combine(fixture.Parent, "fixture project"), result.Project.Root);
		CollectionAssert.Contains(Directory.GetDirectories(fixture.Parent).Select(Path.GetFileName).ToArray(), "fixture project", "The folder has the new case");
		Assert.AreEqual("fixture project.trproj", Path.GetFileName(Directory.GetFiles(result.Project.Root, "*.trproj").Single()));
	}

	[TestMethod]
	public async Task ANameThatIsNotAFileNameIsKeptAndTheFolderAndFileAreSanitized()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);

		ProjectRenameResult result = await _renamer.RenameAsync(project, "Raid: the <Tomb>", renameFolder: true);

		Assert.AreEqual("Raid: the <Tomb>", result.Project.Name);
		Assert.AreEqual(Path.Combine(fixture.Parent, "Raid_ the _Tomb_"), result.Project.Root);
		Assert.AreEqual(Path.Combine(fixture.Parent, "Raid_ the _Tomb_", "Raid_ the _Tomb_.trproj"), result.Project.FilePath);
		Assert.AreEqual("Raid: the <Tomb>", new ProjectFileReader(EngineCatalog.BuiltIn).Read(result.Project.FilePath).Document.Name);
	}

	[TestMethod]
	[DataRow("", ProjectSetupProblem.InvalidName)]
	[DataRow("  ", ProjectSetupProblem.InvalidName)]
	[DataRow("Engine", ProjectSetupProblem.ReservedName)]
	[DataRow("ENGINE", ProjectSetupProblem.ReservedName)]
	public async Task AnEmptyNameAndTheNameEngineAreRefused(string name, ProjectSetupProblem problem)
	{
		(_, Project project) = await OpenAsync(EngineIds.Trle);

		ProjectSetupException exception = await Assert.ThrowsExceptionAsync<ProjectSetupException>(() => _renamer.RenameAsync(project, name, renameFolder: true));

		Assert.AreEqual(problem, exception.Problem);
	}

	[TestMethod]
	public async Task APathThatWasStoredAbsoluteInsideTheProjectIsRelativeAfterTheMove()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);
		ProjectDocument absolute = project.Document with
		{
			LevelsFolder = Path.Combine(fixture.Root, "Levels").Replace('\\', '/'),
			Levels = [new("Moss Garden", Path.Combine(fixture.Root, "Levels", "Moss Garden").Replace('\\', '/'), null)]
		};

		ProjectRenameResult result = await _renamer.RenameAsync(project.WithDocument(absolute), "Renamed Project", renameFolder: true);

		Assert.AreEqual("Levels", result.Project.Document.LevelsFolder);
		Assert.AreEqual("Levels/Moss Garden", result.Project.Document.Levels[0].Folder);
		Assert.IsTrue(Directory.Exists(result.Project.LevelsDirectory));
	}

	[TestMethod]
	public async Task AFolderThatIsInUseIsNotRenamedAndTheProjectStaysAsItWas()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);

		using var held = new FileStream(fixture.Absolute("Script/Script.txt"), FileMode.Open, FileAccess.Read, FileShare.Read);

		string[] before = Scenarios.Snapshot(fixture.Parent);

		try
		{
			_ = await _renamer.RenameAsync(project, "Renamed Project", renameFolder: true);
		}
		catch (ProjectChangeException exception)
		{
			Assert.AreEqual(ProjectChangeProblem.FolderLocked, exception.Problem);
			CollectionAssert.AreEqual(before, Scenarios.Snapshot(fixture.Parent));

			return;
		}

		Assert.Inconclusive("This file system moves a folder that has an open file in it, so the failure cannot be made.");
	}

	[TestMethod]
	public async Task AProjectFileThatCannotBeWrittenMovesTheFolderBack()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);

		// A folder in the way of the new project file: it moves with the project folder, and the new file cannot take its name.
		_ = Directory.CreateDirectory(fixture.Absolute("Renamed Project.trproj"));

		ProjectChangeException exception = await Assert.ThrowsExceptionAsync<ProjectChangeException>(() => _renamer.RenameAsync(project, "Renamed Project", renameFolder: true));

		Assert.AreEqual(ProjectChangeProblem.WriteFailed, exception.Problem);
		Assert.IsTrue(Directory.Exists(fixture.Root), "The folder is back where it was");
		Assert.IsFalse(Directory.Exists(Path.Combine(fixture.Parent, "Renamed Project")));
		Assert.IsTrue(File.Exists(fixture.Absolute("Fixture Project.trproj")), "The old project file is still the project");
	}

	[TestMethod]
	public async Task ACanceledRenameMovesTheFolderBack()
	{
		(FixtureProject fixture, Project project) = await OpenAsync(EngineIds.Trle);
		using var cancellation = new CancellationTokenSource();

		cancellation.Cancel();

		await Cancellation.ExpectAsync(() => _renamer.RenameAsync(project, "Renamed Project", renameFolder: true, cancellation.Token));

		Assert.IsTrue(Directory.Exists(fixture.Root));
		Assert.IsTrue(File.Exists(fixture.Absolute("Fixture Project.trproj")));
		Assert.IsFalse(Directory.Exists(Path.Combine(fixture.Parent, "Renamed Project")));
	}
}
