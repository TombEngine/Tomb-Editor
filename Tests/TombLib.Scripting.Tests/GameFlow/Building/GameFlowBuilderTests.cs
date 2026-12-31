using Nickelony.Toolkit.Subprocess;
using TombLib.Scripting.Building;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.GameFlowScript.Building;
using TombLib.Scripting.GameFlowScript.Compilers;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using DiagnosticSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.Tests.GameFlow.Building;

[TestClass]
public class GameFlowBuilderTests
{
	private static ScriptBuildRequest CreateRequest(ScriptBuilderId id)
		=> new(new BuilderBinding(id, []));

	private static async Task<(ScriptBuildResult Result, List<ScriptBuildOutputLine> Lines)> BuildAsync(
		Directories directories,
		ScriptBuilderId builder,
		FakeProcessRunner runner,
		Func<string, Version?>? readProductVersion = null)
	{
		var lines = new List<ScriptBuildOutputLine>();
		var gameFlowBuilder = new GameFlowBuilder(directories.Workspace, builder, pauseCompiler: false, directories.Paths, runner, readProductVersion ?? (_ => null));

		ScriptBuildResult result = await gameFlowBuilder.BuildAsync(CreateRequest(builder), new SynchronousProgress(lines), CancellationToken.None);

		return (result, lines);
	}

	[TestMethod]
	public async Task GameFlow2_ProducedDataFile_SucceedsAndCopiesItToTheDataFolder()
	{
		using var directories = Directories.Create();
		string? batch = null;
		var runner = new FakeProcessRunner(request =>
		{
			batch = File.ReadAllText(request.FileName);
			File.WriteAllText(Path.Combine(directories.Paths.GameFlow2Directory, "tombpc.dat"), "tr2 data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		(ScriptBuildResult result, List<ScriptBuildOutputLine> lines) = await BuildAsync(directories, GameFlowIds.GameFlow2Builder, runner);

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(0, result.Problems.Count);
		Assert.AreEqual("tr2 data", File.ReadAllText(Path.Combine(directories.EngineFolder, "data", "tombpc.dat")));
		Assert.AreEqual("Script compiled successfully!", lines.Single().Text);
		StringAssert.Contains(batch, "gameflow -Game 2");
	}

	[TestMethod]
	public async Task GameFlow3_WithoutAnExecutable_UsesTheClassicCompilerForTr3()
	{
		using var directories = Directories.Create();
		string? batch = null;
		var runner = new FakeProcessRunner(request =>
		{
			batch = File.ReadAllText(request.FileName);
			File.WriteAllText(Path.Combine(directories.Paths.GameFlow2Directory, "tombpc.dat"), "tr3 data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		(ScriptBuildResult result, _) = await BuildAsync(directories, GameFlowIds.GameFlow3Builder, runner);

		Assert.IsTrue(result.Succeeded);
		StringAssert.Contains(batch, "gameflow -Game 3");
	}

	[TestMethod]
	[DataRow("2.0.0.0", true)]
	[DataRow("2.1", true)]
	[DataRow("1.9.9.9", false)]
	public async Task GameFlow3_ExecutableVersion_DecidesTheCompiler(string productVersion, bool expectsVersion2)
	{
		using var directories = Directories.Create();
		string executable = Path.Combine(directories.EngineFolder, "tomb3.exe");
		File.WriteAllText(executable, "exe");
		ScriptWorkspace workspace = directories.Workspace with { EngineExecutable = executable };
		string? batch = null;
		var runner = new FakeProcessRunner(request =>
		{
			batch = File.ReadAllText(request.FileName);
			File.WriteAllText(Path.Combine(expectsVersion2 ? directories.Paths.GameFlow3Directory : directories.Paths.GameFlow2Directory, expectsVersion2 ? "Script.dat" : "tombpc.dat"), "data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});
		var builder = new GameFlowBuilder(workspace, GameFlowIds.GameFlow3Builder, pauseCompiler: false, directories.Paths, runner, _ => Version.Parse(productVersion));

		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(GameFlowIds.GameFlow3Builder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsTrue(result.Succeeded);
		StringAssert.Contains(batch, expectsVersion2 ? "TRGameFlow Script.txt" : "gameflow -Game 3");
	}

	[TestMethod]
	public async Task GameFlow2_IgnoresTheExecutableVersion()
	{
		using var directories = Directories.Create();
		string executable = Path.Combine(directories.EngineFolder, "tomb2.exe");
		File.WriteAllText(executable, "exe");
		ScriptWorkspace workspace = directories.Workspace with { EngineExecutable = executable };
		string? batch = null;
		var runner = new FakeProcessRunner(request =>
		{
			batch = File.ReadAllText(request.FileName);

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});
		var builder = new GameFlowBuilder(workspace, GameFlowIds.GameFlow2Builder, pauseCompiler: false, directories.Paths, runner, _ => new Version(9, 0));

		await builder.BuildAsync(CreateRequest(GameFlowIds.GameFlow2Builder), new SynchronousProgress([]), CancellationToken.None);

		StringAssert.Contains(batch, "gameflow -Game 2");
	}

	[TestMethod]
	public async Task GameFlow2_NoDataFile_FailsWithOneProblem()
	{
		using var directories = Directories.Create();
		var runner = new FakeProcessRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });

		(ScriptBuildResult result, List<ScriptBuildOutputLine> lines) = await BuildAsync(directories, GameFlowIds.GameFlow2Builder, runner);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(DiagnosticSeverity.Error, result.Problems.Single().Severity);
		Assert.AreEqual("ERROR: Couldn't compile script.", lines.Single().Text);
		Assert.AreEqual(DiagnosticSeverity.Error, lines.Single().Severity);
	}

	[TestMethod]
	public async Task GameFlow2_UnreadableExecutable_IsAFailedBuildNotAnException()
	{
		using var directories = Directories.Create();
		ScriptWorkspace workspace = directories.Workspace with { EngineExecutable = Path.Combine(directories.EngineFolder, "missing.exe") };
		var runner = new FakeProcessRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });
		var builder = new GameFlowBuilder(workspace, GameFlowIds.GameFlow3Builder, pauseCompiler: false, directories.Paths, runner, path => throw new FileNotFoundException("no such file", path));

		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(GameFlowIds.GameFlow3Builder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		StringAssert.Contains(result.Problems.Single().Message, "no such file");
		Assert.IsFalse(runner.RunCalled);
	}

	[TestMethod]
	public async Task GameFlow2_ScriptFolderThatIsTheProjectRoot_StagesTheScriptsWithoutTheStateFolder()
	{
		using var directories = Directories.Create();
		Directory.CreateDirectory(Path.Combine(directories.ScriptFolder, ".tide"));
		File.WriteAllText(Path.Combine(directories.ScriptFolder, ".tide", "settings.json"), "{}");
		bool stateFolderStaged = true;
		var runner = new FakeProcessRunner(_ =>
		{
			stateFolderStaged = Directory.Exists(Path.Combine(directories.Paths.GameFlow2Directory, ".tide"));

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		await BuildAsync(directories, GameFlowIds.GameFlow2Builder, runner);

		Assert.IsFalse(stateFolderStaged);
	}

	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task GameFlow_TwoBuildsAtOnceInOneFolder_EachProjectGetsItsOwnData(bool version2)
	{
		using var first = Directories.Create();
		using var second = Directories.Create();
		string folder = version2 ? first.Paths.GameFlow3Directory : first.Paths.GameFlow2Directory;
		int running = 0;
		int overlapped = 0;

		// The compiler turns the script in the shared folder into the data file, and takes a moment for it.
		var runner = new FakeProcessRunner(request =>
		{
			if (Interlocked.Increment(ref running) > 1)
				_ = Interlocked.Increment(ref overlapped);

			Thread.Sleep(150);
			File.WriteAllText(Path.Combine(folder, version2 ? "Script.dat" : "tombpc.dat"), File.ReadAllText(Path.Combine(folder, "Script.txt")));
			_ = Interlocked.Decrement(ref running);

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		// Two projects over the compiler folder of one installation.
		Task<ScriptBuildResult> Build(Directories project, string script)
		{
			File.WriteAllText(Path.Combine(project.ScriptFolder, "Script.txt"), script);

			ScriptWorkspace workspace = project.Workspace with { EngineExecutable = Path.Combine(project.EngineFolder, "tomb3.exe") };

			return new GameFlowBuilder(workspace, GameFlowIds.GameFlow3Builder, pauseCompiler: false, first.Paths, runner, _ => new Version(version2 ? 2 : 1, 0))
				.BuildAsync(CreateRequest(GameFlowIds.GameFlow3Builder), new SynchronousProgress([]), CancellationToken.None);
		}

		ScriptBuildResult[] results = await Task.WhenAll(Build(first, "first script"), Build(second, "second script"));

		Assert.IsTrue(results.All(static result => result.Succeeded));
		Assert.AreEqual(0, overlapped);
		Assert.AreEqual("first script", File.ReadAllText(Path.Combine(first.EngineFolder, "data", "tombpc.dat")));
		Assert.AreEqual("second script", File.ReadAllText(Path.Combine(second.EngineFolder, "data", "tombpc.dat")));
	}

	[TestMethod]
	public async Task GameFlow2_CanceledWhileTheCompilerWindowWaits_EndsTheCompilerAndGivesTheFolderBack()
	{
		using var directories = Directories.Create();
		using var started = new ManualResetEventSlim();
		using var cancellation = new CancellationTokenSource();

		// The window of the compiler stays open until the token of the build closes it.
		FakeProcessRunner waiting = null!;

		waiting = new FakeProcessRunner(request =>
		{
			started.Set();

			return new ProcessRunResult { Outcome = waiting.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(5)) ? ProcessRunOutcome.Canceled : ProcessRunOutcome.Exited };
		});

		var lines = new List<ScriptBuildOutputLine>();
		Task<ScriptBuildResult> first = new GameFlowBuilder(directories.Workspace, GameFlowIds.GameFlow2Builder, pauseCompiler: true, directories.Paths, waiting, _ => null)
			.BuildAsync(CreateRequest(GameFlowIds.GameFlow2Builder), new SynchronousProgress(lines), cancellation.Token);

		Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(30)));

		await cancellation.CancelAsync();
		await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => first);

		Assert.AreEqual(0, lines.Count, "The build that took over owns the output.");

		var runner = new FakeProcessRunner(request =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.GameFlow2Directory, "tombpc.dat"), "tr2 data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		(ScriptBuildResult result, _) = await BuildAsync(directories, GameFlowIds.GameFlow2Builder, runner).WaitAsync(TimeSpan.FromSeconds(30));

		Assert.IsTrue(result.Succeeded);
	}

	[TestMethod]
	public async Task GameFlow2_WaitsForTheFolder_SaysWhatItWaitsForAndGoesOn()
	{
		using var directories = Directories.Create();
		using var held = new ManualResetEventSlim();
		using var waiting = new ManualResetEventSlim();

		// The build of another project has the folder until this one says that it waits.
		var other = new Thread(() =>
		{
			using IDisposable turn = NgCenterGate.Enter(directories.Paths.GameFlow2Directory, CancellationToken.None);

			held.Set();
			_ = waiting.Wait(TimeSpan.FromSeconds(30));
		});

		other.Start();
		Assert.IsTrue(held.Wait(TimeSpan.FromSeconds(30)));

		var lines = new List<ScriptBuildOutputLine>();
		var runner = new FakeProcessRunner(request =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.GameFlow2Directory, "tombpc.dat"), "tr2 data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		ScriptBuildResult result = await new GameFlowBuilder(directories.Workspace, GameFlowIds.GameFlow2Builder, pauseCompiler: false, directories.Paths, runner, _ => null)
			.BuildAsync(CreateRequest(GameFlowIds.GameFlow2Builder), new CallbackProgress(line => { lines.Add(line); waiting.Set(); }), CancellationToken.None)
			.WaitAsync(TimeSpan.FromSeconds(30));

		other.Join();

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(2, lines.Count);
		StringAssert.StartsWith(lines[0].Text, "Waiting for the GameFlow build of another project.");
	}

	private sealed class CallbackProgress(Action<ScriptBuildOutputLine> report) : IProgress<ScriptBuildOutputLine>
	{
		public void Report(ScriptBuildOutputLine value) => report(value);
	}

	[TestMethod]
	[DataRow(ScriptBuildTrigger.Command, true)]
	[DataRow(ScriptBuildTrigger.Program, false)]
	public async Task ThePause_WaitsForTheUser_AndNeverHoldsTheBuildOfAnAgent(ScriptBuildTrigger trigger, bool pauses)
	{
		using var directories = Directories.Create();
		string? batch = null;

		var runner = new FakeProcessRunner(request =>
		{
			batch = File.ReadAllText(request.FileName);

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		_ = await new GameFlowBuilder(directories.Workspace, GameFlowIds.GameFlow2Builder, pauseCompiler: true, directories.Paths, runner, _ => null)
			.BuildAsync(new ScriptBuildRequest(new BuilderBinding(GameFlowIds.GameFlow2Builder, []), trigger), new SynchronousProgress([]), CancellationToken.None);

		Assert.AreEqual(pauses, batch!.Contains("@pause", StringComparison.Ordinal));
	}

	[TestMethod]
	public void Constructor_NotAGameFlowBuilder_Throws()
	{
		using var directories = Directories.Create();

		Assert.ThrowsException<ArgumentException>(() => new GameFlowBuilder(directories.Workspace, new ScriptBuilderId("ngScripter")));
	}

	[TestMethod]
	public async Task BuildAsync_CanceledBeforeItStarts_ThrowsWithoutRunningAProcess()
	{
		using var directories = Directories.Create();
		var runner = new FakeProcessRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });
		using var cancellation = new CancellationTokenSource();
		await cancellation.CancelAsync();

		await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => BuildAsync(directories, GameFlowIds.GameFlow2Builder, runner, cancellation.Token));

		Assert.IsFalse(runner.RunCalled);
	}

	[TestMethod]
	[DataRow(null, false)]
	[DataRow("1.0", false)]
	[DataRow("1.99.99.99", false)]
	[DataRow("2.0.0.0", true)]
	[DataRow("2.0", true)]
	[DataRow("3.1.2", true)]
	public void UsesVersion2Compiler_FollowsTheProductVersion(string? version, bool expected)
		=> Assert.AreEqual(expected, GameFlowBuilder.UsesVersion2Compiler(version is null ? null : Version.Parse(version)));

	// The numeric parts decide, so a resource string such as "2, 0, 0, 0" counts like "2.0.0.0".
	[TestMethod]
	[DataRow(2, 0, 0, 0, "2, 0, 0, 0", true)]
	[DataRow(2, 0, 0, 0, "2.0", true)]
	[DataRow(2, 1, 0, 0, "unusual", true)]
	[DataRow(1, 9, 9, 9, "1, 9, 9, 9", false)]
	[DataRow(0, 0, 0, 0, null, false)]
	[DataRow(0, 0, 0, 0, "  ", false)]
	[DataRow(0, 0, 0, 0, "2.0.0.0", true)]
	public void DecideProductVersion_TheNumericPartsDecideThenTheString(int major, int minor, int build, int revision, string? text, bool expectsVersion2)
		=> Assert.AreEqual(expectsVersion2, GameFlowBuilder.UsesVersion2Compiler(GameFlowBuilder.DecideProductVersion(major, minor, build, revision, text)));

	[TestMethod]
	public void DecideProductVersion_ProductVersionThatCannotBeRead_Throws()
		=> Assert.ThrowsException<InvalidOperationException>(() => GameFlowBuilder.DecideProductVersion(0, 0, 0, 0, "not a version"));

	[TestMethod]
	public async Task GameFlow3_ProductVersionThatCannotBeRead_IsAFailedBuildAndRunsNoProcess()
	{
		using var directories = Directories.Create();
		ScriptWorkspace workspace = directories.Workspace with { EngineExecutable = Path.Combine(directories.EngineFolder, "tomb3.exe") };
		var runner = new FakeProcessRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });
		var builder = new GameFlowBuilder(workspace, GameFlowIds.GameFlow3Builder, pauseCompiler: false, directories.Paths, runner, _ => GameFlowBuilder.DecideProductVersion(0, 0, 0, 0, "not a version"));

		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(GameFlowIds.GameFlow3Builder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		StringAssert.Contains(result.Problems.Single().Message, "not a version");
		Assert.IsFalse(runner.RunCalled);
	}

	[TestMethod]
	public void GameFlowIds_AreStable()
	{
		Assert.AreEqual("gameFlow", GameFlowIds.Language.Value);
		Assert.AreEqual("gameFlow2", GameFlowIds.GameFlow2Builder.Value);
		Assert.AreEqual("gameFlow3", GameFlowIds.GameFlow3Builder.Value);
	}

	// Overload used by the cancellation test.
	private static async Task<(ScriptBuildResult Result, List<ScriptBuildOutputLine> Lines)> BuildAsync(Directories directories, ScriptBuilderId builder, FakeProcessRunner runner, CancellationToken cancellationToken)
	{
		var gameFlowBuilder = new GameFlowBuilder(directories.Workspace, builder, pauseCompiler: false, directories.Paths, runner, _ => null);
		var lines = new List<ScriptBuildOutputLine>();
		ScriptBuildResult result = await gameFlowBuilder.BuildAsync(CreateRequest(builder), new SynchronousProgress(lines), cancellationToken);

		return (result, lines);
	}

	private sealed class SynchronousProgress : IProgress<ScriptBuildOutputLine>
	{
		private readonly List<ScriptBuildOutputLine> _lines;

		public SynchronousProgress(List<ScriptBuildOutputLine> lines)
			=> _lines = lines;

		public void Report(ScriptBuildOutputLine value)
			=> _lines.Add(value);
	}

	private sealed class Directories : IDisposable
	{
		private Directories(string root)
		{
			Root = root;

			string application = Path.Combine(root, "Application");

			EngineFolder = Path.Combine(root, "Engine");
			ScriptFolder = Path.Combine(root, "Script");
			Paths = new GameFlowCompilerPaths(application);

			Directory.CreateDirectory(Path.Combine(EngineFolder, "data"));
			Directory.CreateDirectory(ScriptFolder);
			Directory.CreateDirectory(Paths.GameFlow2Directory);
			Directory.CreateDirectory(Paths.GameFlow3Directory);
			File.WriteAllText(Path.Combine(ScriptFolder, "Script.txt"), "script content");

			var profile = new ScriptEngineProfile(new("test"), [new LanguageBinding(GameFlowIds.Language, ".", ["*.txt"], [])], [], [], [], null);

			Workspace = new ScriptWorkspace(root, ScriptFolder, EngineFolder, profile, new ScriptResourceLocator(application));
		}

		public string Root { get; }

		public string EngineFolder { get; }

		public string ScriptFolder { get; }

		public GameFlowCompilerPaths Paths { get; }

		public ScriptWorkspace Workspace { get; }

		public static Directories Create()
			=> new(Path.Combine(Path.GetTempPath(), "GameFlowBuilderTests_" + Guid.NewGuid().ToString("N")));

		public void Dispose()
		{
			if (Directory.Exists(Root))
				Directory.Delete(Root, recursive: true);
		}
	}

	private sealed class FakeProcessRunner : IProcessRunner
	{
		private readonly Func<ProcessRunRequest, ProcessRunResult> _run;

		public FakeProcessRunner(Func<ProcessRunRequest, ProcessRunResult> run)
			=> _run = run;

		public bool RunCalled { get; private set; }

		public CancellationToken Token { get; private set; }

		public ProcessRunResult Run(ProcessRunRequest request, CancellationToken cancellationToken = default)
		{
			RunCalled = true;
			Token = cancellationToken;

			return _run(request);
		}

		public Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult(Run(request, cancellationToken));
	}
}
