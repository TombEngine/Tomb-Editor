using TombIDE.Agent;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The commands of an agent that import a game folder and change the folders of a project: by the rules of the Import Project page and the Game page, with an argument or a refusal where the page asks.
/// </summary>
[TestClass]
public class ProjectSetupCommandsTests
{
	private ShellParts _parts = null!;
	private AgentCommandRunner _runner = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_runner = new AgentCommandRunner(new ProjectSetupCommands(_parts.Shell, new ProjectImporter(EngineCatalog.BuiltIn), new ProjectFolderService(_parts.Documents), _parts.StatusBar, _parts.Text));
	}

	[TestCleanup]
	public void Delete()
	{
		_runner.Dispose();
		_parts.Dispose();
	}

	[TestMethod]
	public async Task AGameFolderBecomesAProjectAsThePlanSays_AndAProjectIsNotImportedAgain()
	{
		FixtureProject game = _parts.Workspace.CreateProject(EngineIds.Trle, new FixtureOptions { WithExternalLevel = false }, "Classic Game");

		File.Delete(game.TrprojPath);

		// Without level files: what the import changes in them is a matter of the importer.
		Directory.Delete(game.Absolute("Levels"), recursive: true);

		ImportPlanResult plan = await _runner.ReadAsync<ImportPlanResult>(AgentCommandIds.GetImportPlan, new ImportPlanArguments(game.Absolute("PLAY.exe")));

		Assert.IsTrue(plan.CanImport);
		Assert.AreEqual(game.Root, plan.Folder);
		Assert.AreEqual("Classic Game", plan.SuggestedName);
		CollectionAssert.AreEqual(new[] { EngineIds.Trle }, plan.Engines.ToArray());
		Assert.IsTrue(plan.CreatesLevelsFolder);
		Assert.IsFalse(Directory.Exists(plan.LevelsFolder), "A plan writes nothing.");

		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.ImportProject, new ImportProjectArguments(game.Root, Engine: EngineIds.Ten)), "leave the engines");
		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.ImportProject, new ImportProjectArguments(game.Root, ScriptFolder: Path.Combine(game.Root, "no such folder"))), "FolderMissing");
		Assert.IsNull((await _runner.ReadAsync<ImportPlanResult>(AgentCommandIds.GetImportPlan, new ImportPlanArguments(game.Root))).ExistingProjectFile, "A refusal writes nothing.");

		ImportProjectAnswer imported = await _runner.ReadAsync<ImportProjectAnswer>(AgentCommandIds.ImportProject, new ImportProjectArguments(game.Root, Name: "Old Classic"));

		Assert.AreEqual("Old Classic", _parts.Shell.ActiveSession?.Name);
		Assert.AreEqual(_parts.Shell.ActiveSession?.ProjectFile, imported.Project.ProjectFile);
		Assert.IsTrue(Directory.Exists(plan.LevelsFolder));

		ImportPlanResult again = await _runner.ReadAsync<ImportPlanResult>(AgentCommandIds.GetImportPlan, new ImportPlanArguments(game.Root));

		Assert.IsFalse(again.CanImport);
		Assert.AreEqual(imported.Project.ProjectFile, again.ExistingProjectFile);
		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.ImportProject, new ImportProjectArguments(game.Root)), "projects.open");
	}

	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task AnImportThatIsDoneAnswersWithTheBackup_WhenItIsCanceledOrDoesNotOpen(bool opens)
	{
		FixtureProject game = _parts.Workspace.CreateProject(EngineIds.Trle, new FixtureOptions { WithExternalLevel = false }, "Classic Game");

		File.Delete(game.TrprojPath);
		Directory.Delete(game.Absolute("Levels"), recursive: true);

		using var cancellation = new CancellationTokenSource();

		var importer = new FinishedImporter(new ProjectImporter(EngineCatalog.BuiltIn), result =>
		{
			cancellation.Cancel();

			if (!opens)
				File.Delete(result.Project.FilePath);

			return result with { BackupFolder = "The Backup", Prj2FilesUpdated = 3, Failures = [new Prj2UpdateFailure("Locked.prj2", "It is in use.")], Repairs = [new Prj2Repair("Old.prj2", "It was changed.")] };
		});

		using var runner = new AgentCommandRunner(new ProjectSetupCommands(_parts.Shell, importer, new ProjectFolderService(_parts.Documents), _parts.StatusBar, _parts.Text));

		if (opens)
		{
			ImportProjectAnswer imported = await runner.ReadAsync<ImportProjectAnswer>(AgentCommandIds.ImportProject, new ImportProjectArguments(game.Root), cancellation.Token);

			Assert.AreEqual("The Backup", imported.BackupFolder);
			CollectionAssert.AreEqual(new[] { "Old.prj2: It was changed." }, imported.Repairs.ToArray());
			Assert.AreEqual(_parts.Shell.ActiveSession?.ProjectFile, imported.Project.ProjectFile);

			return;
		}

		string refusal = await runner.RefusedAsync(AgentCommandIds.ImportProject, new ImportProjectArguments(game.Root));

		StringAssert.Contains(refusal, "The Backup");
		StringAssert.Contains(refusal, "3 .prj2 files were changed");
		StringAssert.Contains(refusal, "Locked.prj2: It is in use.");
		StringAssert.Contains(refusal, "Old.prj2: It was changed.");
		StringAssert.Contains(refusal, "projects.open");
	}

	/// <summary>Imports for real, and then lets the test act before the command goes on.</summary>
	private sealed class FinishedImporter(IProjectImporter inner, Func<ProjectImportResult, ProjectImportResult> finished) : IProjectImporter
	{
		public ProjectImportPlan Plan(string projectFolder)
			=> inner.Plan(projectFolder);

		public async Task<ProjectImportResult> ImportAsync(ImportProjectRequest request, IProgress<ProjectImportProgress>? progress = null, CancellationToken cancellationToken = default)
			=> finished(await inner.ImportAsync(request, progress, cancellationToken));
	}

	[TestMethod]
	public async Task ALevelsFolderChangesOnlyWhenTheLevelsThatLeaveAreAccepted()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Trng);
		string old = session.Session.Project.LevelsDirectory;
		string folder = Directory.CreateDirectory(Path.Combine(session.Root, "New Levels")).FullName;

		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.SetProjectFolder, new SetProjectFolderArguments(ProjectFolderKind.Levels, folder)), "Moss Garden");
		Assert.AreEqual(old, session.Session.Project.LevelsDirectory);

		SetProjectFolderResult changed = await _runner.ReadAsync<SetProjectFolderResult>(AgentCommandIds.SetProjectFolder, new SetProjectFolderArguments(ProjectFolderKind.Levels, folder, AllowLevelsToLeave: true));

		Assert.AreEqual(folder, session.Session.Project.LevelsDirectory);
		Assert.AreEqual(old, changed.OldFolder);
		CollectionAssert.AreEquivalent(new[] { "Moss Garden", "Salt Cellar" }, changed.LevelsThatLeft.ToArray());
		CollectionAssert.AreEqual(new[] { "Harbor Vault" }, session.Session.Project.Document.Levels.Select(static level => level.Name).ToArray(), "An external level stays.");
		Assert.IsFalse(session.HasOperation);

		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.SetProjectFolder, new SetProjectFolderArguments(ProjectFolderKind.Levels, folder)), "NothingToChange");
		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.SetProjectFolder, new SetProjectFolderArguments(ProjectFolderKind.Script, Path.Combine(session.Root, "none"))), "FolderMissing");
	}
}
