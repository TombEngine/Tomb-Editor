using System.Diagnostics;
using TombIDE.Core.Engines;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Launching;

/// <summary>
/// Stopping a game that TombIDE started, with programs that really run: a launcher that starts an engine and is gone before the game is stopped, as the launcher of a project is.
/// </summary>
[TestClass]
[DoNotParallelize]
public class GameRunsTests
{
	private static readonly TimeSpan s_wait = TimeSpan.FromSeconds(10);
	private static readonly string s_shell = Path.Combine(Environment.SystemDirectory, "cmd.exe");

	private readonly List<Process> _ownPrograms = [];

	private FixtureWorkspace _workspace = null!;
	private GameRuns _runs = null!;
	private GameStopper _stopper = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_runs = new GameRuns();
		_stopper = new GameStopper(_runs);
	}

	[TestCleanup]
	public void Delete()
	{
		foreach (Process program in _ownPrograms)
		{
			if (!program.HasExited)
				program.Kill(entireProcessTree: true);

			program.WaitForExit();
			program.Dispose();
		}

		_runs.Dispose();
		_workspace.Dispose();
	}

	[TestMethod]
	[Timeout(120000)]
	public async Task TheEngineOfALauncherThatEndedIsStopped_AndAGameOfTheUserGoesOn()
	{
		(Project project, string engine) = await OpenAsync();
		Process users = StartByHand(engine);

		Process launcher = StartLauncher(project, $"/c \"\"{engine}\" /q /k\"");

		_runs.Add(project, launcher);
		await WaitForAsync(() => Count(engine) == 2, "the engine that the launcher starts");
		launcher.Kill();
		await launcher.WaitForExitAsync();

		GameStopResult result = await _stopper.StopStartedAsync(project, s_wait);

		Assert.AreEqual(Path.GetFileName(engine), string.Join(", ", result.Stopped));
		Assert.AreEqual(0, result.Failed.Count);
		Assert.IsFalse(users.HasExited, "The user started this one.");

		result = await _stopper.StopAsync(project, s_wait);

		Assert.AreEqual(1, result.Stopped.Count, "The other way stops every program of the engine folder.");
		Assert.IsTrue(users.HasExited);
	}

	[TestMethod]
	[Timeout(120000)]
	public async Task NothingIsStopped_WhenTombIdeStartedNoGame()
	{
		(Project project, string engine) = await OpenAsync();
		Process users = StartByHand(engine);

		GameStopResult result = await _stopper.StopStartedAsync(project, s_wait);

		Assert.AreEqual(0, result.Stopped.Count + result.Failed.Count);
		Assert.IsFalse(users.HasExited);
	}

	[TestMethod]
	[Timeout(120000)]
	public async Task TheLauncherRemembersWhatItStarts()
	{
		(Project project, _) = await OpenAsync();
		var launcher = new GameLauncher(new GameProcessProbe(), new ShellStarter(), new WindowsLauncherFiles(), _runs);

		File.Copy(s_shell, project.FindLauncher()!, overwrite: true);

		Assert.AreEqual(GameLaunchStatus.Ready, launcher.Launch(project).Status);
		Assert.AreEqual(1, (await _stopper.StopStartedAsync(project, s_wait)).Stopped.Count);
		Assert.AreEqual(GameLaunchStatus.Ready, launcher.Evaluate(project).Status, "It does not run any more.");
	}

	[TestMethod]
	[DataRow(10, true, DisplayName = "The launcher")]
	[DataRow(11, true, DisplayName = "The engine that it started")]
	[DataRow(12, true, DisplayName = "What the engine started")]
	[DataRow(20, false, DisplayName = "A program that names the id of the launcher, and is older")]
	[DataRow(21, false, DisplayName = "A game that the older program started")]
	[DataRow(30, false, DisplayName = "A game whose starter has ended")]
	[DataRow(31, false, DisplayName = "A game whose starter has ended, and a later program has its id")]
	[DataRow(40, false, DisplayName = "Two programs that name each other")]
	public void AProgramIsOfTheLauncher_OnlyWhenTheLauncherWasThereBefore(int id, bool expected)
	{
		GameRuns.ProgramStart launcher = Program(10, parentId: 5, minute: 60);

		var running = new List<GameRuns.ProgramStart>
		{
			Program(11, parentId: 10, minute: 61),
			Program(12, parentId: 11, minute: 62),
			Program(20, parentId: 10, minute: 1),
			Program(21, parentId: 20, minute: 90),
			Program(30, parentId: 99, minute: 90),
			Program(31, parentId: 12, minute: 30),
			Program(40, parentId: 41, minute: 70),
			Program(41, parentId: 40, minute: 70)
		};

		GameRuns.ProgramStart asked = id == launcher.Id ? launcher : running.Single(program => program.Id == id);

		Assert.AreEqual(expected, GameRuns.IsOrDescendsFrom(asked, launcher, other => running.Where(program => program.Id == other).Select(static program => (GameRuns.ProgramStart?)program).SingleOrDefault()));

		static GameRuns.ProgramStart Program(int id, int parentId, int minute)
			=> new(id, parentId, DateTime.UnixEpoch.AddMinutes(minute));
	}

	private async Task<(Project Project, string Engine)> OpenAsync()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Tr2x);
		ProjectOpenResult result = await new ProjectOpener(EngineCatalog.BuiltIn).OpenAsync(fixture.TrprojPath);
		Project project = result.Project ?? throw new AssertFailedException("The project did not open: " + result.Status);
		string engine = Path.Combine(project.EngineRoot, "Game.exe");

		File.Copy(s_shell, engine, overwrite: true);

		return (project, engine);
	}

	private Process StartByHand(string engine)
	{
		Process program = Process.Start(CreateStart(engine, "/q /k"))!;

		_ownPrograms.Add(program);

		return program;
	}

	private static Process StartLauncher(Project project, string arguments)
	{
		string launcher = Path.Combine(project.Root, "Starter.exe");

		File.Copy(s_shell, launcher, overwrite: true);

		return Process.Start(CreateStart(launcher, arguments))!;
	}

	// An open input keeps the shell waiting.
	private static ProcessStartInfo CreateStart(string file, string arguments)
		=> new(file, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, WorkingDirectory = Path.GetDirectoryName(file)! };

	private static int Count(string file)
	{
		Process[] programs = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file));

		Array.ForEach(programs, static program => program.Dispose());

		return programs.Length;
	}

	private static async Task WaitForAsync(Func<bool> condition, string what)
	{
		var watch = Stopwatch.StartNew();

		while (!condition())
		{
			Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(30), "No sign of " + what);
			await Task.Delay(50);
		}
	}

	// Starts a program that waits, without the window that the shell would give it.
	private sealed class ShellStarter : IProgramStarter
	{
		public void Start(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
			=> StartAndHold(fileName, arguments, workingDirectory)?.Dispose();

		public Process? StartAndHold(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
			=> Process.Start(CreateStart(fileName, "/q /k"));

		public void OpenFolder(string folder) => throw new NotSupportedException();

		public void OpenFile(string path) => throw new NotSupportedException();

		public void OpenAddress(string address) => throw new NotSupportedException();

		public void Reveal(string path) => throw new NotSupportedException();
	}
}
