using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The start and the stop of a game without a message box: the caller gets the outcome.
/// </summary>
[TestClass]
public class GameStepsTests
{
	private readonly RecordingStopper _stopper = new();

	private ShellParts _parts = null!;
	private GameSteps _steps = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts([new EmptySessionPageFactory(), new TestPageFactory(ShellPageIds.Script)]);
		_steps = new GameSteps(new GameLauncher(_parts.Probe, _parts.Starter), _stopper, _parts.StatusBar, _parts.Text);
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	[TestMethod]
	public async Task AGameThatStartsIsToldInTheStatusBar()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		GameLaunchDecision decision = await _steps.StartAsync(session);

		Assert.AreEqual(GameLaunchStatus.Ready, decision.Status);
		Assert.AreEqual(1, _parts.Starter.Programs.Count);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.Launch.Started");
	}

	[TestMethod]
	public async Task AGameThatIsCanceledWhileThePagesWriteDoesNotStart()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		using var cancellation = new CancellationTokenSource();

		session.RegisterPendingWork(() =>
		{
			cancellation.Cancel();

			return Task.CompletedTask;
		});

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => _steps.StartAsync(session, cancellation.Token));
		Assert.AreEqual(0, _parts.Starter.Programs.Count);
	}

	[TestMethod]
	public async Task AGameThatRunsIsNotStartedAgain()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		_parts.Probe.Running.Add("TombEngine.exe");

		Assert.AreEqual(GameLaunchStatus.AlreadyRunning, (await _steps.StartAsync(session)).Status);
		Assert.AreEqual(0, _parts.Starter.Programs.Count);
	}

	[TestMethod]
	public async Task AProgramThatWindowsCannotStartReachesTheCallerWithoutABox()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		_parts.Starter.Failure = new IOException("denied");

		_ = await Assert.ThrowsExceptionAsync<ProcessStartException>(() => _steps.StartAsync(session));

		Assert.AreEqual(0, _parts.Prompts.Errors.Count);
	}

	[TestMethod]
	public async Task StoppingActsOnTheProjectAndTellsWhatEnded()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		GameStopResult result = await _steps.StopAsync(session);

		CollectionAssert.AreEqual(new[] { "TombEngine.exe" }, result.Stopped.ToArray());
		Assert.AreEqual(session.Session.Project.FilePath, _stopper.Projects.Single());
	}

	private sealed class RecordingStopper : IGameStopper
	{
		public Task<GameStopResult> StopStartedAsync(Project project, TimeSpan wait, CancellationToken cancellationToken = default)
			=> StopAsync(project, wait, cancellationToken);

		public List<string> Projects { get; } = [];

		public Task<GameStopResult> StopAsync(Project project, TimeSpan wait, CancellationToken cancellationToken = default)
		{
			Projects.Add(project.FilePath);

			return Task.FromResult(new GameStopResult(["TombEngine.exe"], []));
		}
	}
}
