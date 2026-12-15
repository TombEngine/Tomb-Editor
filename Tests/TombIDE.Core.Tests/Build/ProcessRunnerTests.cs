using Nickelony.Toolkit.Subprocess;
using System.Diagnostics;
using System.Text;

namespace TombIDE.Core.Tests.Build;

/// <summary>
/// What the IDE relies on from the process runner of the Toolkit (plan step 3.5 started with a runner of its own, and the Toolkit one replaced it), checked on the command interpreter of
/// Windows, which every machine that runs the IDE has: the lines of both streams, the exit code, a program that is not there, a cancellation that kills the whole process tree, and a
/// run that ends although a surviving child keeps the pipes open. Nothing of the repository is started.
/// </summary>
[TestClass]
public class ProcessRunnerTests
{
	private static readonly string s_cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

	private readonly ProcessRunner _runner = new();

	private static ProcessRunRequest Cmd(string command, List<(string Text, bool IsError)>? lines = null)
	{
		object gate = new();

		return new ProcessRunRequest
		{
			FileName = s_cmd,
			ArgumentList = ["/c", command],
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = Encoding.UTF8,
			StandardErrorEncoding = Encoding.UTF8,
			StandardOutputLineReceived = line =>
			{
				lock (gate)
					lines?.Add((line, false));
			},
			StandardErrorLineReceived = line =>
			{
				lock (gate)
					lines?.Add((line, true));
			}
		};
	}

	[TestMethod]
	public async Task TheLinesOfTheProgramAreReportedAsTheyAre_AndTheExitCodeIsReturned()
	{
		var lines = new List<(string Text, bool IsError)>();

		ProcessRunResult result = await _runner.RunAsync(Cmd("echo first& echo second& exit /b 7", lines));

		Assert.AreEqual(ProcessRunOutcome.Exited, result.Outcome);
		Assert.AreEqual(7, result.ExitCode);
		CollectionAssert.AreEqual(new[] { "first", "second" }, lines.Select(line => line.Text).ToArray());
		Assert.IsFalse(lines.Any(line => line.IsError));
	}

	[TestMethod]
	public async Task TheErrorStreamIsMarked()
	{
		var lines = new List<(string Text, bool IsError)>();

		ProcessRunResult result = await _runner.RunAsync(Cmd("echo oops>&2", lines));

		Assert.AreEqual(0, result.ExitCode);
		Assert.AreEqual(("oops", true), lines.Single());
	}

	[TestMethod]
	public async Task AnArgumentWithASpaceAndAnAmpersandIsQuotedForTheProgram_NotParsedByAShell()
	{
		var lines = new List<(string Text, bool IsError)>();
		ProcessRunRequest request = Cmd("echo", lines) with { ArgumentList = ["/c", "echo", "a b&c"] };

		ProcessRunResult result = await _runner.RunAsync(request);

		// The interpreter echoes the quotes it was given: the argument arrived as one token, and the ampersand did not start a second command.
		Assert.AreEqual(0, result.ExitCode);
		Assert.AreEqual("\"a b&c\"", lines.Single().Text);
	}

	[TestMethod]
	public async Task AProgramThatIsNotThere_IsAStartFailure()
	{
		string missing = Path.Combine(Path.GetTempPath(), "no-such-program-" + Guid.NewGuid().ToString("N") + ".exe");

		ProcessRunResult result = await _runner.RunAsync(Cmd("echo never") with { FileName = missing });

		Assert.AreEqual(ProcessRunOutcome.StartFailed, result.Outcome);
		Assert.IsNotNull(result.Exception);
	}

	[TestMethod]
	public async Task ACancellation_KillsTheProgramAndItsChildren_AndIsReportedAsCanceled()
	{
		using var source = new CancellationTokenSource();
		var firstLine = new TaskCompletionSource();
		var watch = Stopwatch.StartNew();

		// cmd starts ping as a child process, and ping runs for half a minute: the output streams only end when the child is gone too.
		ProcessRunRequest request = Cmd("ping -n 30 127.0.0.1") with { StandardOutputLineReceived = _ => firstLine.TrySetResult() };

		Task<ProcessRunResult> run = _runner.RunAsync(request, source.Token);

		await firstLine.Task.WaitAsync(TimeSpan.FromSeconds(20));

		source.Cancel();

		ProcessRunResult result = await run;

		Assert.AreEqual(ProcessRunOutcome.Canceled, result.Outcome);
		Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(20), "The child process was not killed: the run lasted " + watch.Elapsed);
	}

	[TestMethod]
	public async Task ACancellationBeforeTheStart_StartsNothing()
	{
		using var source = new CancellationTokenSource();

		source.Cancel();

		ProcessRunResult result = await _runner.RunAsync(Cmd("echo never") with { StandardOutputLineReceived = _ => Assert.Fail("Nothing should run.") }, source.Token);

		Assert.AreEqual(ProcessRunOutcome.CanceledBeforeStart, result.Outcome);
	}

	[TestMethod]
	public async Task AChildThatSurvivesTheProgramAndKeepsThePipesOpen_DoesNotKeepTheRunFromEnding()
	{
		var watch = Stopwatch.StartNew();

		// start /b leaves ping running with the pipes of cmd after cmd has exited. The run waits for the pipes only for a bounded time.
		ProcessRunResult result = await _runner.RunAsync(Cmd("start /b ping -n 40 127.0.0.1 > nul & exit /b 0") with { OutputDrainGracePeriod = TimeSpan.FromSeconds(1) });

		Assert.AreEqual(ProcessRunOutcome.Exited, result.Outcome);
		Assert.AreEqual(0, result.ExitCode);
		Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(25), "The run waited for the child: " + watch.Elapsed);
	}
}
