using Nickelony.Toolkit.Subprocess;
using TombLib.Scripting.Building;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.Profiles;
using DiagnosticSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.Tests.ClassicScript.Building;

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
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(ClassicScriptIds.NgCenterBuilder), new SynchronousProgress(lines), CancellationToken.None);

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
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(ClassicScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(DiagnosticSeverity.Error, result.Problems.Single().Severity);
		Assert.AreEqual("compiler failure", result.Problems.Single().Message);
	}

	[TestMethod]
	public async Task NgCenter_ProcessStartFailure_IsAFailedBuildNotAnException()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ => throw new InvalidOperationException("process start failed"));

		var builder = new NgCenterBuilder(directories.Workspace, useNewIncludeMethod: false, directories.Paths, runner);
		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(ClassicScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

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
		await builder.BuildAsync(CreateRequest(ClassicScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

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
		await builder.BuildAsync(CreateRequest(ClassicScriptIds.NgCenterBuilder), new SynchronousProgress([]), CancellationToken.None);

		CollectionAssert.AreEqual(new[] { "English.txt", "Script.txt" }, staged);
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
			() => builder.BuildAsync(CreateRequest(ClassicScriptIds.NgCenterBuilder), new SynchronousProgress([]), cancellation.Token));
		Assert.IsFalse(runner.RunCalled);
	}
}
