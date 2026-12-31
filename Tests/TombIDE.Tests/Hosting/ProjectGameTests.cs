using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Utilities;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The games of the open projects as extensions start and stop them, over a whole shell. No program really runs: that part is with the launcher itself (<c>GameRunsTests</c>).
/// </summary>
[TestClass]
[DoNotParallelize]
public class ProjectGameTests
{
	private readonly FakeStopper _stopper = new();

	private ShellParts _parts = null!;
	private ProjectGame _game = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts();

		_game = new ProjectGame(
			_parts.Shell,
			new ProjectOpening(_parts.Shell, _parts.Text),
			new GameSteps(_parts.Launcher, _stopper, _parts.StatusBar, _parts.Text),
			_parts.Probe,
			new GameLogReader(new LogCleaner(_parts.Recycler)),
			_parts.Text);
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private ProjectId Open(string name, string engine, out ProjectSessionViewModel session)
	{
		session = WpfTestHost.Await(_parts.OpenAsync(name, engine));
		WpfTestHost.Await(session.WhenStartedAsync());

		return new ProjectId(session.Session.Id);
	}

	[TestMethod]
	[Timeout(120000)]
	public void TheGameOfTheNamedProjectStarts_AsLaunchGameStartsIt() => WpfTestHost.Run(() =>
	{
		ProjectId first = Open("First", EngineIds.Ten, out ProjectSessionViewModel session);

		_ = Open("Second", EngineIds.Ten, out _);

		ProjectOutcome outcome = WpfTestHost.Await(_game.StartAsync(first));

		Assert.AreEqual((OutcomeKind.Done, null, first), (outcome.Kind, outcome.Reason, outcome.Project!.Id));

		(string file, string[] arguments, string? folder) = _parts.Starter.Programs.Single();

		StringAssert.StartsWith(file, session.Root);
		_parts.Starter.Programs.Clear();
		_parts.Shell.SwitchTo(session);
		WpfTestHost.Await(session.Actions.LaunchGameAsync());
		Assert.AreEqual((file, string.Join(" ", arguments), folder), (_parts.Starter.Programs.Single().FileName, string.Join(" ", _parts.Starter.Programs[0].Arguments), _parts.Starter.Programs[0].WorkingDirectory));
	});

	[TestMethod]
	[Timeout(120000)]
	public void AGameThatRunsIsNotStartedAgain() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", EngineIds.Ten, out _);

		Assert.IsFalse(WpfTestHost.Await(_game.IsRunningAsync(id)));
		_parts.Probe.Running.Add("TombEngine.exe");
		Assert.IsTrue(WpfTestHost.Await(_game.IsRunningAsync(id)));
		Assert.AreEqual(OutcomeKind.Unchanged, WpfTestHost.Await(_game.StartAsync(id)).Kind);
		Assert.AreEqual(0, _parts.Starter.Programs.Count);
	});

	[TestMethod]
	[Timeout(120000)]
	public void WhatKeepsTheGameFromStartingIsAReason_AndNeverABox() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", EngineIds.Trng, out ProjectSessionViewModel session);
		string script = Path.Combine(session.Session.Project.EngineRoot, session.Session.Project.Engine.Features.CompiledScriptFile!);

		File.Delete(script);
		Check("NeedsCompiledScript", _game.StartAsync(id));

		File.WriteAllText(script, string.Empty);

		using (session.BeginOperation("Publish"))
			Check("Busy.Message", _game.StartAsync(id));

		_parts.Starter.Failure = new ProcessStartException("PLAY.exe", new IOException("No luck."));
		Check("Launch.Failed", _game.StartAsync(id));
		Assert.AreEqual(0, _parts.Prompts.Errors.Count + _parts.Prompts.Information.Count);
	});

	[TestMethod]
	[Timeout(120000)]
	public void OnlyAGameThatTombIdeStartedIsStopped() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", EngineIds.Ten, out ProjectSessionViewModel session);

		Assert.AreEqual(OutcomeKind.Unchanged, WpfTestHost.Await(_game.StopAsync(id)).Kind, "Nothing runs.");

		_parts.Probe.Running.Add("TombEngine.exe");
		Check("NotStartedHere", _game.StopAsync(id));

		_stopper.Result = new GameStopResult(["TombEngine.exe"], []);

		ProjectOutcome stopped = WpfTestHost.Await(_game.StopAsync(id));

		Assert.AreEqual((OutcomeKind.Done, "TombEngine.exe"), (stopped.Kind, stopped.StoppedPrograms.Single()));

		_stopper.Result = new GameStopResult(["PLAY.exe"], ["TombEngine.exe"]);
		Check("StopFailed", _game.StopAsync(id));
		Assert.AreEqual("PLAY.exe", WpfTestHost.Await(_game.StopAsync(id)).StoppedPrograms.Single(), "It ended all the same.");
		Assert.IsTrue(_stopper.Projects.All(project => project == session.Session.Project));
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheLogsAreFound_TheLastOneFirst() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", EngineIds.Ten, out ProjectSessionViewModel session);
		Project project = session.Session.Project;
		string folder = Path.Combine(project.EngineRoot, project.Engine.Logs.Folders[0]);

		if (Directory.Exists(folder))
			Directory.Delete(folder, recursive: true);

		_ = Directory.CreateDirectory(folder);

		string[] files = [Path.Combine(folder, "older.txt"), Path.Combine(folder, "newer.txt")];

		for (int index = 0; index < files.Length; index++)
		{
			File.WriteAllText(files[index], "text");
			File.SetLastWriteTimeUtc(files[index], DateTime.UtcNow.AddHours(index + 1));
		}

		CollectionAssert.AreEqual(files.Reverse().ToArray(), WpfTestHost.Await(_game.GetLogFilesAsync(id))!.Take(2).ToArray());
	});

	[TestMethod]
	[Timeout(120000)]
	public void AnIdThatWasKeptAfterTheProjectClosedDoesNothing_AndNeitherDoesACanceledCall() => WpfTestHost.Run(() =>
	{
		ProjectId id = Open("First", EngineIds.Ten, out ProjectSessionViewModel session);
		var canceled = new CancellationToken(canceled: true);

		_ = Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(_game.StartAsync(id, canceled)));
		_ = Assert.ThrowsException<OperationCanceledException>(() => WpfTestHost.Await(_game.StopAsync(id, canceled)));

		Assert.IsTrue(WpfTestHost.Await(_parts.Shell.CloseSessionAsync(session)));
		_parts.Probe.Running.Add("TombEngine.exe");

		Check("NotOpen", _game.StartAsync(id));
		Check("NotOpen", _game.StopAsync(id));
		Assert.IsFalse(WpfTestHost.Await(_game.IsRunningAsync(id)));
		Assert.IsNull(WpfTestHost.Await(_game.GetLogFilesAsync(id)));
		Assert.AreEqual(0, _parts.Starter.Programs.Count + _stopper.Projects.Count);
	});

	private static void Check(string reason, Task<ProjectOutcome> refused)
	{
		ProjectOutcome outcome = WpfTestHost.Await(refused);

		Assert.AreEqual(OutcomeKind.Refused, outcome.Kind);
		StringAssert.Contains(outcome.Reason, reason);
	}

	private sealed class FakeStopper : IGameStopper
	{
		public List<Project> Projects { get; } = [];

		public GameStopResult Result { get; set; } = new([], []);

		public Task<GameStopResult> StopAsync(Project project, TimeSpan wait, CancellationToken cancellationToken = default)
			=> throw new AssertFailedException("This one stops the games of the user too.");

		public Task<GameStopResult> StopStartedAsync(Project project, TimeSpan wait, CancellationToken cancellationToken = default)
		{
			Projects.Add(project);

			return Task.FromResult(Result);
		}
	}
}
