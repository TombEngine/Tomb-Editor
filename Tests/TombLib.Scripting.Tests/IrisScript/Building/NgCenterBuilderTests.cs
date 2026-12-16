using Nickelony.Toolkit.Subprocess;
using System.Security.Cryptography;
using System.Text;
using TombLib.Scripting.Building;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.IrisScript.Compilers;
using TombLib.Scripting.Profiles;
using DiagnosticSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.Tests.IrisScript.Building;

[TestClass]
public class NgCenterBuilderTests
{
	private static ScriptBuildRequest CreateRequest(ScriptBuilderId id)
		=> new(new BuilderBinding(id, []));

	[TestMethod]
	public async Task NgCenter_SuccessfulRun_ReportsTheLogAndProblemsFromItsErrorAndWarningLines()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt"), "Scanning English.txt\r\nWARNING: unexpected number of extensions\r\nCompilation complete");
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});
		var lines = new List<ScriptBuildOutputLine>();

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress(lines), CancellationToken.None);

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual("script data", File.ReadAllText(Path.Combine(directories.EngineFolder, "Script.dat")));
		CollectionAssert.AreEqual(
			new[] { "Scanning English.txt", "WARNING: unexpected number of extensions", "Compilation complete" },
			lines.Select(line => line.Text).ToArray());
		Assert.AreEqual(DiagnosticSeverity.Warning, lines[1].Severity);

		ScriptProblem problem = result.Problems.Single();

		Assert.AreEqual(DiagnosticSeverity.Warning, problem.Severity);
		Assert.AreEqual("unexpected number of extensions", problem.Message);
		Assert.IsNull(problem.Range);
		Assert.AreEqual("NG Center", problem.Source);
	}

	[TestMethod]
	public async Task NgCenter_AnInstallFolderWithNonAsciiSymbols_FailsWithAnErrorLine_AndNeverStartsNgCenter()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var paths = new IrisScriptCompilerPaths(Path.Combine(directories.Root, "Caf\u00e9"));
		bool ngCenterStarted = false;
		var runner = new FakeProcessRunner(request =>
		{
			ngCenterStarted |= request.FileName == paths.NGCExecutable;

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});
		var lines = new List<ScriptBuildOutputLine>();

		_ = Directory.CreateDirectory(paths.VGEScriptDirectory);

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress(lines), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.IsFalse(ngCenterStarted);
		StringAssert.Contains(result.Problems.Single().Message, "non-ASCII");
		Assert.AreEqual(DiagnosticSeverity.Error, lines.Single().Severity);
		StringAssert.StartsWith(lines.Single().Text, "ERROR:");
	}

	[TestMethod]
	public async Task NgCenter_AMissingSettingsFile_IsABuildErrorNamingTheFile_InTheLanguageOfTheHost()
	{
		using var directories = ExternalCompilerDirectories.Create();
		string file = Path.Combine(directories.Paths.InternalNGCDirectory, "center_settings.bin");
		var runner = directories.CreateRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });
		var lines = new List<ScriptBuildOutputLine>();

		File.Delete(file);

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner, describeSetupProblem: exception => "[" + exception.Problem + "] " + exception.Detail);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress(lines), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual("[SettingsMissing] " + file, result.Problems.Single().Message);
		Assert.AreEqual("ERROR: [SettingsMissing] " + file, lines.Single().Text);
	}

	[TestMethod]
	public async Task NgCenter_ErrorLog_FailsWithAnErrorProblem()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt"), "ERROR: compiler failure");
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(DiagnosticSeverity.Error, result.Problems.Single().Severity);
		Assert.AreEqual("compiler failure", result.Problems.Single().Message);
	}

	[TestMethod]
	public async Task NgCenter_NoScriptDatAndACleanLog_FailsWithAFallbackProblem()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt"), "Scanning English.txt");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(DiagnosticSeverity.Error, result.Problems.Single().Severity);
		Assert.AreEqual("NG Center", result.Problems.Single().Source);
	}

	[TestMethod]
	public async Task NgCenter_NoLogAtAll_FailsWithAFallbackProblem()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(1, result.Problems.Count);
	}

	[TestMethod]
	public async Task NgCenter_IndentedErrorLine_FailsTheVerdictAndStillHasAProblem()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "LastCompilerLog.txt"), "  ERROR: indented failure");
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(1, result.Problems.Count);
		Assert.AreEqual(DiagnosticSeverity.Error, result.Problems.Single().Severity);
	}

	[TestMethod]
	public async Task NgCenter_ProcessStartFailure_IsAFailedBuildNotAnException()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ => throw new InvalidOperationException("process start failed"));

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(DiagnosticSeverity.Error, result.Problems.Single().Severity);
		StringAssert.Contains(result.Problems.Single().Message, "process start failed");
	}

	[TestMethod]
	public async Task NgCenter_NewIncludeMethod_MergesTheIncludesBeforeTheRun()
	{
		using var directories = ExternalCompilerDirectories.Create();
		File.WriteAllText(Path.Combine(directories.ScriptFolder, "Script.txt"), "#INCLUDE \"inc.txt\"\r\n");
		File.WriteAllText(Path.Combine(directories.ScriptFolder, "inc.txt"), "Included line");
		string? staged = null;
		var runner = directories.CreateRunner(_ =>
		{
			staged = File.ReadAllText(Path.Combine(directories.Paths.VGEScriptDirectory, "Script.txt"));
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: true, directories.Paths, runner);
		await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		StringAssert.Contains(staged, "Included line");
		StringAssert.Contains(staged, "<INC.TXT>");
	}

	[TestMethod]
	public async Task NgCenter_ScriptFolderThatIsTheProjectRoot_StagesTheScriptsWithoutTheStateFolder()
	{
		using var directories = ExternalCompilerDirectories.Create();
		Directory.CreateDirectory(Path.Combine(directories.ScriptFolder, ".tide", "state"));
		File.WriteAllText(Path.Combine(directories.ScriptFolder, ".tide", "state", "tabs.json"), "[]");
		File.WriteAllText(Path.Combine(directories.ScriptFolder, "English.txt"), "[Strings]");
		string[]? staged = null;
		var runner = directories.CreateRunner(_ =>
		{
			staged = [.. Directory.GetFileSystemEntries(directories.Paths.VGEScriptDirectory, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(directories.Paths.VGEScriptDirectory, path)).Order()];

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);
		await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		CollectionAssert.AreEqual(new[] { "English.txt", "Script.txt" }, staged);
	}

	[TestMethod]
	public async Task NgCenter_Windows1252AndUtf8Files_ReachTheStagingFolderAsIdenticalWindows1252Text()
	{
		using var directories = ExternalCompilerDirectories.Create();
		string text = "#INCLUDE \"inc.txt\"\r\nName= café crème\r\n";
		File.WriteAllBytes(Path.Combine(directories.ScriptFolder, "Script.txt"), new System.Text.UTF8Encoding(false).GetBytes(text));
		File.WriteAllBytes(Path.Combine(directories.ScriptFolder, "inc.txt"), TombLib.Scripting.IO.ScriptEncodings.Windows1252.GetBytes("Legend= über\r\n"));
		byte[]? staged = null;
		var runner = directories.CreateRunner(_ =>
		{
			staged = File.ReadAllBytes(Path.Combine(directories.Paths.VGEScriptDirectory, "Script.txt"));

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: true, directories.Paths, runner);
		await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		string merged = TombLib.Scripting.IO.ScriptEncodings.Windows1252.GetString(staged!);

		StringAssert.Contains(merged, "Legend= über");
		StringAssert.Contains(merged, "Name= café crème");
		Assert.IsFalse(merged.Contains('?', StringComparison.Ordinal), "No character may become a question mark.");
	}

	[TestMethod]
	public async Task NgCenter_CharacterOutsideWindows1252_FailsTheBuildAtThatCharacterWithoutRunningNgCenter()
	{
		using var directories = ExternalCompilerDirectories.Create();
		string scriptPath = Path.Combine(directories.ScriptFolder, "Script.txt");
		File.WriteAllText(scriptPath, "[Level]\r\nName= ab中cd\r\n", new System.Text.UTF8Encoding(false));
		bool ngCenterRan = false;
		var runner = directories.CreateRunner(_ =>
		{
			ngCenterRan = true;

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.IsFalse(ngCenterRan);

		ScriptProblem problem = result.Problems.Single();

		Assert.AreEqual(scriptPath, problem.FilePath);
		Assert.AreEqual(DiagnosticSeverity.Error, problem.Severity);
		Assert.AreEqual(new Nickelony.CodeKit.Text.TextPositionRange(new Nickelony.CodeKit.Text.TextPosition(1, 8), new Nickelony.CodeKit.Text.TextPosition(1, 9)), problem.Range);
		StringAssert.Contains(problem.Message, "Windows-1252");
	}

	[TestMethod]
	public async Task NgCenter_CanceledBeforeItStarts_ThrowsWithoutRunningAProcess()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });
		using var cancellation = new CancellationTokenSource();
		await cancellation.CancelAsync();

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);

		await Assert.ThrowsExceptionAsync<TaskCanceledException>(
			() => builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), cancellation.Token));
		Assert.IsFalse(runner.RunCalled);
	}

	// The folder of NG Center is shared by every project of the IDE: a build sees the plugin scripts of its own project, and builds take turns.

	[TestMethod]
	public async Task NgCenter_SeesThePluginScriptsOfItsOwnProjectOnly_NotThoseThatAnotherProjectLeft()
	{
		using var directories = ExternalCompilerDirectories.Create();
		string ngCenter = directories.Paths.InternalNGCDirectory;
		string plugins = Path.Combine(directories.Root, "Plugins");

		_ = Directory.CreateDirectory(Path.Combine(plugins, "Sound"));
		File.WriteAllText(Path.Combine(ngCenter, "plugin_other.script"), "left by another project");
		File.WriteAllText(Path.Combine(ngCenter, "NG_Center.exe"), "the compiler");
		File.WriteAllText(Path.Combine(plugins, "Sound", "plugin_sound.script"), "sound");
		File.WriteAllText(Path.Combine(plugins, "plugin_video.script"), "video");
		File.WriteAllText(Path.Combine(plugins, "Sound", "readme.txt"), "not a script");

		string[] seen = [];
		var runner = directories.CreateRunner(_ =>
		{
			// The settings file of NG Center is written before each build; it is not a plugin script.
			seen = [.. Directory.GetFiles(ngCenter).Select(Path.GetFileName).Where(static name => name != "center_settings.bin").Order()!];
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		var builder = new NgCenterBuilder(directories.CreateWorkspace(plugins), useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsTrue(result.Succeeded);
		CollectionAssert.AreEqual(new[] { "NG_Center.exe", "plugin_sound.script", "plugin_video.script" }, seen, "The scripts of the other project are gone; the compiler and the plugins of this project are there.");
	}

	[TestMethod]
	public async Task NgCenter_AProjectWithoutPlugins_SeesNoPluginScript()
	{
		using var directories = ExternalCompilerDirectories.Create();
		string ngCenter = directories.Paths.InternalNGCDirectory;

		File.WriteAllText(Path.Combine(ngCenter, "plugin_other.script"), "left by another project");

		string[] seen = ["not run"];
		var runner = directories.CreateRunner(_ =>
		{
			seen = [.. Directory.GetFiles(ngCenter, "plugin_*.script").Select(Path.GetFileName)!];
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		var builder = new NgCenterBuilder(directories.CreateWorkspace(pluginsFolder: null), useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(0, seen.Length);
	}

	[TestMethod]
	public async Task NgCenter_TwoBuildsAtOnceInOneFolder_NeverRunTogether()
	{
		using var directories = ExternalCompilerDirectories.Create();
		int running = 0;
		int overlapped = 0;

		FakeProcessRunner CreateRunner() => directories.CreateRunner(request =>
		{
			if (Interlocked.Increment(ref running) > 1)
				_ = Interlocked.Increment(ref overlapped);

			Thread.Sleep(150);
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");
			_ = Interlocked.Decrement(ref running);

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		// Two projects over the folder of NG Center of one installation.
		var firstBuilder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, CreateRunner());
		var secondBuilder = new NgCenterBuilder(directories.CreateWorkspace(pluginsFolder: null), useNewIncludeMethod: false, directories.Paths, CreateRunner());

		ScriptBuildResult[] results = await Task.WhenAll(
			firstBuilder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None),
			secondBuilder.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None));

		Assert.IsTrue(results.All(static result => result.Succeeded));
		Assert.AreEqual(0, overlapped, "NG Center works inside one folder: two builds at once would clear each other's copy and read each other's log.");
	}

	[TestMethod]
	public async Task NgCenter_ABuildThatWaitsForTheTurn_CanBeCanceledWithoutRunningAProcess()
	{
		using var directories = ExternalCompilerDirectories.Create();
		using var started = new ManualResetEventSlim();
		using var release = new ManualResetEventSlim();

		var runningRunner = directories.CreateRunner(request =>
		{
			started.Set();
			_ = release.Wait(TimeSpan.FromSeconds(30));
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});
		var waitingRunner = directories.CreateRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });

		Task<ScriptBuildResult> first = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runningRunner)
			.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(30)), "The first build runs.");

		using var cancellation = new CancellationTokenSource();
		Task<ScriptBuildResult> second = new NgCenterBuilder(directories.CreateWorkspace(pluginsFolder: null), useNewIncludeMethod: false, directories.Paths, waitingRunner)
			.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), cancellation.Token);

		await Task.Delay(100);
		Assert.IsFalse(second.IsCompleted, "The second build waits for the turn.");

		await cancellation.CancelAsync();

		await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => second);
		Assert.IsFalse(waitingRunner.RunCalled);

		release.Set();

		Assert.IsTrue((await first).Succeeded, "The turn is given back: the build that held it finishes.");
	}

	[TestMethod]
	[DataRow(@"C:\Program Files\TombIDE\TIDE\NGC")]
	[DataRow(@"c:\program files\tombide\tide\ngc\")]
	[DataRow(@"C:\Program Files\TombIDE\TIDE\..\TIDE\NGC")]
	public void NgCenter_TheNameOfTheTurnIsTheOneThatEarlierTombIdeReleasesUse(string folder)
	{
		// An earlier TombIDE release and every build of this one meet on this name, so it must never change: "Local\TombIDE.NgCenter." and the SHA-256 of the full path of the folder,
		// without a trailing separator, in upper case.
		string normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)).ToUpperInvariant();
		string expected = @"Local\TombIDE.NgCenter." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));

		Assert.AreEqual(expected, NgCenterGate.NameFor(folder));
		Assert.AreEqual(NgCenterGate.NameFor(@"C:\Program Files\TombIDE\TIDE\NGC"), NgCenterGate.NameFor(folder));
	}

	[TestMethod]
	public async Task NgCenter_ATurnThatAnotherProcessHolds_HoldsTheBuildUntilItIsGivenBack()
	{
		using var directories = ExternalCompilerDirectories.Create();
		using var holding = new ManualResetEventSlim();
		using var release = new ManualResetEventSlim();

		// The turn is a mutex of the Windows session: a thread that holds it by its name stands for an earlier TombIDE release, or another instance of this one, building in the same folder.
		var other = new Thread(() =>
		{
			using var mutex = new Mutex(initiallyOwned: false, NgCenterGate.NameFor(directories.Paths.InternalNGCDirectory + Path.DirectorySeparatorChar));

			_ = mutex.WaitOne();
			holding.Set();
			_ = release.Wait(TimeSpan.FromSeconds(30));
			mutex.ReleaseMutex();
		});

		other.Start();
		Assert.IsTrue(holding.Wait(TimeSpan.FromSeconds(30)));

		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		Task<ScriptBuildResult> build = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner)
			.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		await Task.Delay(150);
		Assert.IsFalse(runner.RunCalled, "The build waits while the other process builds.");

		release.Set();
		other.Join();

		Assert.IsTrue((await build).Succeeded);
		Assert.IsTrue(runner.RunCalled);
	}

	[TestMethod]
	public async Task NgCenter_ATurnThatAKilledProcessNeverGaveBack_IsTakenByTheNextBuild()
	{
		using var directories = ExternalCompilerDirectories.Create();

		// A thread that ends while it holds the mutex leaves it abandoned, as a process that is killed during its build does.
		var killed = new Thread(() => new Mutex(initiallyOwned: false, NgCenterGate.NameFor(directories.Paths.InternalNGCDirectory)).WaitOne());

		killed.Start();
		killed.Join();

		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.VGEDirectory, "Script.dat"), "script data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		ScriptBuildResult result = await new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner)
			.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None)
			.WaitAsync(TimeSpan.FromSeconds(30));

		Assert.IsTrue(result.Succeeded);
	}

	[TestMethod]
	public async Task NgCenter_BuildsInTheFoldersOfTwoInstallations_DoNotWaitForEachOther()
	{
		using var busy = ExternalCompilerDirectories.Create();
		using var free = ExternalCompilerDirectories.Create();

		using var holding = new ManualResetEventSlim();
		using var release = new ManualResetEventSlim();

		// The turn belongs to the thread that took it, so a thread of its own holds the folder of the other installation.
		var other = new Thread(() =>
		{
			using IDisposable turn = NgCenterGate.Enter(busy.Paths.InternalNGCDirectory, CancellationToken.None);

			holding.Set();
			_ = release.Wait(TimeSpan.FromSeconds(30));
		});

		other.Start();
		Assert.IsTrue(holding.Wait(TimeSpan.FromSeconds(30)));

		var runner = free.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(free.Paths.VGEDirectory, "Script.dat"), "script data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		ScriptBuildResult result = await new NgCenterBuilder(free.Workspace, useNewIncludeMethod: false, free.Paths, runner)
			.BuildAsync(CreateRequest(IrisScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None)
			.WaitAsync(TimeSpan.FromSeconds(30));

		Assert.IsTrue(result.Succeeded);

		release.Set();
		other.Join();
	}
}
