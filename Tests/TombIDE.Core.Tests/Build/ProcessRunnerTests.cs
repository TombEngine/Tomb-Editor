using System.Diagnostics;
using TombIDE.Core.Processes;
using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests.Build;

/// <summary>
/// The real process runner (plan step 3.5) on the command interpreter of Windows, which every machine that runs the IDE has: the lines of both streams, the exit code, a program that is
/// not there, and a cancellation that kills the whole process tree. Nothing of the repository is started.
/// </summary>
[TestClass]
public class ProcessRunnerTests
{
	private static readonly string s_cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

	private readonly ProcessRunner _runner = new();

	private static ProcessRequest Cmd(string command)
		=> new(s_cmd, ["/c", command]);

	[TestMethod]
	public async Task TheLinesOfTheProgramAreReportedAsTheyAre_AndTheExitCodeIsReturned()
	{
		var lines = new List<ProcessLine>();

		int exitCode = await _runner.RunAsync(Cmd("echo first& echo second& exit /b 7"), new SynchronousProgress<ProcessLine>(lines.Add));

		Assert.AreEqual(7, exitCode);
		CollectionAssert.AreEqual(new[] { "first", "second" }, lines.Select(line => line.Text).ToArray());
		Assert.IsFalse(lines.Any(line => line.IsError));
	}

	[TestMethod]
	public async Task TheErrorStreamIsMarked()
	{
		var lines = new List<ProcessLine>();

		int exitCode = await _runner.RunAsync(Cmd("echo oops>&2"), new SynchronousProgress<ProcessLine>(lines.Add));

		Assert.AreEqual(0, exitCode);
		Assert.AreEqual(new ProcessLine("oops", IsError: true), lines.Single());
	}

	[TestMethod]
	public async Task AnArgumentWithASpaceAndAnAmpersandIsQuotedForTheProgram_NotParsedByAShell()
	{
		var lines = new List<ProcessLine>();

		// The interpreter echoes the quotes it was given: the argument arrived as one token, and the ampersand did not start a second command.
		int exitCode = await _runner.RunAsync(new ProcessRequest(s_cmd, ["/c", "echo", "a b&c"]), new SynchronousProgress<ProcessLine>(lines.Add));

		Assert.AreEqual(0, exitCode);
		Assert.AreEqual("\"a b&c\"", lines.Single().Text);
	}

	[TestMethod]
	public async Task AProgramThatIsNotThere_IsAStartException()
	{
		string missing = Path.Combine(Path.GetTempPath(), "no-such-program-" + Guid.NewGuid().ToString("N") + ".exe");

		ProcessStartException exception = await Assert.ThrowsExceptionAsync<ProcessStartException>(
			() => _runner.RunAsync(new ProcessRequest(missing, []), new SynchronousProgress<ProcessLine>(_ => { })));

		Assert.AreEqual(missing, exception.FileName);
	}

	[TestMethod]
	public async Task ACancellation_KillsTheProgramAndItsChildren_AndThrows()
	{
		using var source = new CancellationTokenSource();
		var firstLine = new TaskCompletionSource();
		var progress = new SynchronousProgress<ProcessLine>(_ => firstLine.TrySetResult());
		var watch = Stopwatch.StartNew();

		// cmd starts ping as a child process, and ping runs for half a minute: the output streams only end when the child is gone too.
		Task<int> run = _runner.RunAsync(Cmd("ping -n 30 127.0.0.1"), progress, source.Token);

		await firstLine.Task.WaitAsync(TimeSpan.FromSeconds(20));

		source.Cancel();

		await Cancellation.ExpectAsync(() => run);

		Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(20), "The child process was not killed: the run lasted " + watch.Elapsed);
	}

	[TestMethod]
	public async Task ACancellationBeforeTheStart_StartsNothing()
	{
		using var source = new CancellationTokenSource();

		source.Cancel();

		await Cancellation.ExpectAsync(() => _runner.RunAsync(Cmd("echo never"), new SynchronousProgress<ProcessLine>(_ => Assert.Fail("Nothing should run.")), source.Token));
	}
}
