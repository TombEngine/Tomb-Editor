using TombIDE.Core.Launching;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// What a project does from the title bar and from Shift+Alt+R and F4 (plan step 4.2a): the launch gate, its messages, and the explorer.
/// </summary>
[TestClass]
public class ProjectActionsTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts([new EmptySessionPageFactory(), new TestPageFactory(ShellPageIds.Script)]);

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	[TestMethod]
	public async Task LaunchingStartsTheGameAndSaysSo()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		await session.StartAsync();

		GameLaunchDecision decision = await session.Actions.LaunchGameAsync();

		Assert.AreEqual(GameLaunchStatus.Ready, decision.Status);
		Assert.AreEqual(1, _parts.Starter.Programs.Count);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.Launch.Started");
		StringAssert.Contains(_parts.StatusBar.Message, "Verdant Temple");
	}

	[TestMethod]
	public async Task ABlockedLaunchTellsTheUserAndTakesThemToTheScriptingStudio()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Tomb of the Lamp", EngineIds.Trle);

		GameLaunchDecision decision = await session.Actions.LaunchGameAsync();

		Assert.AreEqual(GameLaunchStatus.NeedsCompiledScript, decision.Status);
		Assert.AreEqual(0, _parts.Starter.Programs.Count);
		CollectionAssert.Contains(_parts.Prompts.Information, "TombIDE.Shell.Launch.NeedsCompiledScript");
		Assert.AreEqual(ShellPageIds.Script, session.Navigation.Current?.PageId);
	}

	[TestMethod]
	public async Task ARunningGameIsReportedAndNotStartedAgain()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		_parts.Probe.Running.Add("TombEngine.exe");

		GameLaunchDecision decision = await session.Actions.LaunchGameAsync();

		Assert.AreEqual(GameLaunchStatus.AlreadyRunning, decision.Status);
		Assert.AreEqual(0, _parts.Starter.Programs.Count);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.Launch.AlreadyRunning");
	}

	[TestMethod]
	public async Task AnUnstartableLauncherIsAnErrorBoxAndNotACrash()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		_parts.Starter.Failure = new IOException("denied");

		_ = await session.Actions.LaunchGameAsync();

		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.Contains(_parts.Prompts.Errors[0], "TombIDE.Shell.Launch.Failed");
	}

	[TestMethod]
	public async Task TheFolderOfTheProjectOpensInTheExplorer()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		await session.Actions.OpenProjectFolderAsync();

		CollectionAssert.AreEqual(new[] { session.Root }, _parts.Starter.Folders);
	}

	[TestMethod]
	public async Task TheCommandsActOnTheProjectInFrontAndWaitForItToLoad()
	{
		TaskCompletionSource gate = new();

		_parts.Preparation.Gate = gate;

		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.IsTrue(session.IsStarting, "The loading view shows while the studio files are made.");
		Assert.IsFalse(_parts.Shell.LaunchGameCommand.CanExecute(null), "Launch Game is disabled until the project is loaded (design V08).");
		Assert.IsFalse(_parts.Shell.OpenProjectFolderCommand.CanExecute(null));

		gate.SetResult();

		for (int attempt = 0; attempt < 100 && session.IsStarting; attempt++)
			await Task.Delay(20);

		Assert.IsTrue(_parts.Shell.LaunchGameCommand.CanExecute(null));

		await _parts.Shell.LaunchGameCommand.ExecuteAsync(null);

		Assert.AreEqual(1, _parts.Starter.Programs.Count);
	}

	[TestMethod]
	public void WithNoProjectInFrontTheCommandsCannotRun()
	{
		Assert.IsFalse(_parts.Shell.LaunchGameCommand.CanExecute(null));
		Assert.IsFalse(_parts.Shell.OpenProjectFolderCommand.CanExecute(null));
	}
}

/// <summary>A page that a test can navigate to.</summary>
internal sealed class TestPageFactory(string id) : ISessionPageFactory
{
	public string Id => id;

	public string TitleKey => "TombIDE.Shell.Modes." + char.ToUpperInvariant(id[0]) + id[1..] + ".Title";

	public ShellPageViewModel Create(ProjectSessionViewModel session)
		=> new EmptySessionPageViewModel(session);
}
