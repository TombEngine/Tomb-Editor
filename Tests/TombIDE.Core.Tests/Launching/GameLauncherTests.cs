using TombIDE.Core.Engines;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Launching;

/// <summary>
/// The launch gate and the start of the game ([SHELL-HOTKEYS], plan step 4.2a): what the engine needs comes from its data, and nothing starts when the gate says no.
/// </summary>
[TestClass]
public class GameLauncherTests
{
	private readonly FakeGameProbe _probe = new();
	private readonly FakeProgramStarter _starter = new();

	private FixtureWorkspace _workspace = null!;
	private GameLauncher _launcher = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_launcher = new GameLauncher(_probe, _starter);
	}

	[TestCleanup]
	public void Delete()
		=> _workspace.Dispose();

	private async Task<(Project Project, FixtureProject Fixture)> OpenAsync(string engineId, FixtureOptions? options = null)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId, options);
		ProjectOpenResult result = await new ProjectOpener(EngineCatalog.BuiltIn).OpenAsync(fixture.TrprojPath);

		return (result.Project ?? throw new AssertFailedException("The project did not open: " + result.Status), fixture);
	}

	[TestMethod]
	public async Task TheTombEngineStartsItsLauncherInDebugMode()
	{
		(Project project, FixtureProject fixture) = await OpenAsync(EngineIds.Ten);

		GameLaunchDecision decision = _launcher.Launch(project);

		Assert.AreEqual(GameLaunchStatus.Ready, decision.Status);
		Assert.AreEqual(1, _starter.Programs.Count);
		Assert.AreEqual(fixture.Absolute("PLAY.exe"), _starter.Programs[0].FileName, ignoreCase: true);
		CollectionAssert.AreEqual(new[] { "-debug" }, _starter.Programs[0].Arguments);
		Assert.AreEqual(fixture.Root, _starter.Programs[0].WorkingDirectory, ignoreCase: true);
	}

	[TestMethod]
	public async Task AnEngineWithoutADebugArgumentStartsItsLauncherWithNone()
	{
		(Project project, FixtureProject fixture) = await OpenAsync(EngineIds.Tr2x);

		GameLaunchDecision decision = _launcher.Launch(project);

		Assert.AreEqual(GameLaunchStatus.Ready, decision.Status);
		Assert.AreEqual(0, _starter.Programs[0].Arguments.Length);
		Assert.AreEqual(fixture.Absolute("PLAY.exe"), _starter.Programs[0].FileName, ignoreCase: true);
	}

	[TestMethod]
	public async Task AnEngineThatReadsACompiledScriptIsBlockedUntilItExists()
	{
		(Project project, FixtureProject fixture) = await OpenAsync(EngineIds.Trle);

		GameLaunchDecision blocked = _launcher.Launch(project);

		Assert.AreEqual(GameLaunchStatus.NeedsCompiledScript, blocked.Status);
		Assert.AreEqual("script.dat", blocked.MissingFile);
		Assert.AreEqual(0, _starter.Programs.Count, "A blocked game is not started.");

		File.WriteAllText(Path.Combine(project.EngineRoot, "script.dat"), "compiled");

		Assert.AreEqual(GameLaunchStatus.Ready, _launcher.Launch(project).Status);
		Assert.AreEqual(1, _starter.Programs.Count);
		Assert.IsTrue(fixture.Root.Length > 0);
	}

	[TestMethod]
	public async Task TheCompiledScriptOfTheOlderEnginesIsInTheirDataFolder()
	{
		// The data of the engine names the file, relative to the engine folder: nothing here knows which engine it is.
		foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines.Where(static engine => engine.Features.CompiledScriptFile is not null))
		{
			(Project project, _) = await OpenAsync(engine.Id);

			GameLaunchDecision decision = _launcher.Evaluate(project);

			Assert.AreEqual(GameLaunchStatus.NeedsCompiledScript, decision.Status, engine.Id);
			Assert.AreEqual(project.Engine.Features.CompiledScriptFile, decision.MissingFile, engine.Id);
		}
	}

	[TestMethod]
	public async Task AGameThatRunsIsNotStartedTwice()
	{
		(Project project, _) = await OpenAsync(EngineIds.Ten);

		_probe.Running.Add("TombEngine.exe");

		GameLaunchDecision decision = _launcher.Launch(project);

		Assert.AreEqual(GameLaunchStatus.AlreadyRunning, decision.Status);
		CollectionAssert.AreEqual(new[] { "TombEngine.exe" }, decision.RunningPrograms.ToArray());
		Assert.AreEqual(0, _starter.Programs.Count);
	}

	[TestMethod]
	public async Task AProjectWithNoProgramHasNothingToLaunch()
	{
		(Project project, FixtureProject fixture) = await OpenAsync(EngineIds.Ten);

		File.Delete(fixture.Absolute("PLAY.exe"));

		foreach (string file in Directory.EnumerateFiles(project.EngineRoot, "*.exe", SearchOption.AllDirectories))
			File.Delete(file);

		// The layout of the project folder is read when the project is created, so the project is opened again.
		project = (await new ProjectOpener(EngineCatalog.BuiltIn).OpenAsync(project.FilePath)).Project ?? throw new AssertFailedException("The project did not open.");

		GameLaunchDecision decision = _launcher.Launch(project);

		Assert.AreEqual(GameLaunchStatus.NoLauncher, decision.Status);
		Assert.IsNull(decision.LauncherPath);
		Assert.AreEqual(0, _starter.Programs.Count);
	}

	[TestMethod]
	public async Task AnUnstartableLauncherThrowsTheStartFailure()
	{
		(Project project, _) = await OpenAsync(EngineIds.Ten);

		_starter.Failure = new IOException("no");

		Assert.ThrowsException<ProcessStartException>(() => _launcher.Launch(project));
	}
}
