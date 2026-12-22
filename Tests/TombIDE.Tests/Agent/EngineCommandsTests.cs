using TombIDE.Agent;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The commands of an agent for the engine of a project: the state and the update are those of the Update Engine page, the project is busy while the update runs, and the logs go to the recycle bin.
/// </summary>
[TestClass]
public class EngineCommandsTests
{
	private ShellParts _parts = null!;
	private AgentCommandRunner _runner = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_runner = new AgentCommandRunner(new EngineCommands(_parts.Shell, _parts.EngineStatus, _parts.LevelServices.LogCleaner, _parts.StatusBar, _parts.Text));
	}

	[TestCleanup]
	public void Delete()
	{
		_runner.Dispose();
		_parts.Dispose();
	}

	private static EngineUpdateStatus Status(Project project, EngineUpdateState state, string installed)
		=> new(project.Engine, Version.Parse(installed), new Version(2, 0, 2, 0), state, BlockReason: null, new EnginePackage { Engine = project.Engine.Id, Version = new Version(2, 0, 2, 0), FilePath = "TEN.zip", SourceName = "Bundled", SizeBytes = 1 }, ["Engine/Bin/"]);

	[TestMethod]
	public async Task AnUpdateRunsOnlyFromTheStateThatAllowsIt_AndAnswersWithTheBackup()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		_parts.EngineUpdates.Status = static project => Status(project, EngineUpdateState.Available, "1.9.1.0");

		EngineStatusResult status = await _runner.ReadAsync<EngineStatusResult>(AgentCommandIds.GetEngineStatus, new ProjectArguments());

		Assert.AreEqual(EngineUpdateState.Available, status.State);
		Assert.IsTrue(status.CanUpdate);
		Assert.IsFalse(status.CanReapply);
		CollectionAssert.AreEqual(new[] { "Engine/Bin/" }, status.ReplacedPaths.ToArray());

		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.UpdateProjectEngine, new UpdateEngineArguments(Reapply: true)), "is not up to date");

		EngineUpdateAnswer updated = await _runner.ReadAsync<EngineUpdateAnswer>(AgentCommandIds.UpdateProjectEngine, new UpdateEngineArguments());

		Assert.AreEqual("1.9.1.0", updated.From);
		Assert.AreEqual("2.0.2.0", updated.To);
		Assert.IsFalse(updated.Reapplied);
		StringAssert.StartsWith(updated.BackupFolder, session.Root);
		Assert.IsFalse(session.HasOperation);

		_parts.EngineUpdates.Status = static project => Status(project, EngineUpdateState.UpToDate, "2.0.2.0");

		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.UpdateProjectEngine, new UpdateEngineArguments()), "reapply");
		Assert.IsTrue((await _runner.ReadAsync<EngineUpdateAnswer>(AgentCommandIds.UpdateProjectEngine, new UpdateEngineArguments(Reapply: true))).Reapplied);
		Assert.AreEqual(2, _parts.EngineUpdates.Updates.Count, "A refusal starts nothing.");
	}

	[TestMethod]
	public async Task AnUpdateIsRefusedWhileSomethingBlocksIt_AndTheProjectIsBusyWhileItRuns()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		_parts.EngineUpdates.Status = static project => Status(project, EngineUpdateState.Available, "1.9.1.0");
		_parts.EngineUpdates.Blockers.Add(new UpdateBlocker(UpdateBlockerKind.GameRunning, "TombEngine.exe"));

		EngineStatusResult status = await _runner.ReadAsync<EngineStatusResult>(AgentCommandIds.GetEngineStatus, new ProjectArguments());

		Assert.IsFalse(status.CanUpdate);
		Assert.AreEqual(UpdateBlockerKind.GameRunning, status.Blockers.Single().Kind);
		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.UpdateProjectEngine, new UpdateEngineArguments()), "game.stop");
		Assert.AreEqual(0, _parts.EngineUpdates.Updates.Count);

		_parts.EngineUpdates.Blockers.Clear();
		_parts.EngineUpdates.Gate = new TaskCompletionSource();

		Task<EngineUpdateAnswer> running = _runner.ReadAsync<EngineUpdateAnswer>(AgentCommandIds.UpdateProjectEngine, new UpdateEngineArguments());

		Assert.IsTrue(session.HasOperation);
		Assert.IsFalse(await _parts.Shell.CloseSessionAsync(session));
		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.UpdateProjectEngine, new UpdateEngineArguments()), "busy");

		_parts.EngineUpdates.Gate.SetResult();
		_ = await running;

		Assert.IsFalse(session.HasOperation);
	}

	[TestMethod]
	public async Task AFailedUpdateSaysWhetherTheFilesAreBack()
	{
		_ = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		_parts.EngineUpdates.Status = static project => Status(project, EngineUpdateState.Available, "1.9.1.0");
		_parts.EngineUpdates.Failure = new IOException("The disk is full.");

		StringAssert.Contains(await _runner.RefusedAsync(AgentCommandIds.UpdateProjectEngine, new UpdateEngineArguments()), "The disk is full.");
	}

	[TestMethod]
	public async Task ACancellationAfterTheFilesAreReplacedStillAnswersWithTheBackup()
	{
		_ = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		using var cancellation = new CancellationTokenSource();

		_parts.EngineUpdates.Status = static project => Status(project, EngineUpdateState.Available, "1.9.1.0");
		_parts.EngineUpdates.Replaced = () =>
		{
			cancellation.Cancel();

			// The state after the update is still being read when the command looks at the token.
			_parts.EngineUpdates.StatusReady = Task.Delay(100);
		};

		EngineUpdateAnswer updated = await _runner.ReadAsync<EngineUpdateAnswer>(AgentCommandIds.UpdateProjectEngine, new UpdateEngineArguments(), cancellation.Token);

		Assert.AreEqual("2.0.2.0", updated.To);
		Assert.AreNotEqual(string.Empty, updated.BackupFolder);
	}

	[TestMethod]
	public async Task TheLogsOfTheGameGoToTheRecycleBin()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		string engine = session.Session.Project.EngineRoot;

		Assert.AreEqual(0, (await _runner.ReadAsync<DeleteLogsResult>(AgentCommandIds.DeleteGameLogs, new ProjectArguments())).Found.Count);

		string folder = Directory.CreateDirectory(Path.Combine(engine, "logs")).FullName;

		File.WriteAllText(Path.Combine(folder, "TENLog.txt"), "log");

		DeleteLogsResult deleted = await _runner.ReadAsync<DeleteLogsResult>(AgentCommandIds.DeleteGameLogs, new ProjectArguments());

		Assert.IsTrue(deleted.Found.Count > 0);
		Assert.AreEqual(deleted.Found.Count, deleted.Removed);
		Assert.AreEqual(0, deleted.Left.Count);
		Assert.IsTrue(_parts.Recycler.Recycled.Count > 0);
	}
}
