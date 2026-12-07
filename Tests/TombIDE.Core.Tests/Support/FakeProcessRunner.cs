using Nickelony.Toolkit.Subprocess;
using System.ComponentModel;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// A process runner that starts nothing: it records the request, reads the file that the program is given while it "runs", gives the lines of the script to the line callbacks of
/// the request and ends with an exit code, or waits until it is canceled.
/// </summary>
internal sealed class FakeProcessRunner : IProcessRunner
{
	private readonly List<(string Line, bool IsError)> _script = [];

	public int ExitCode { get; set; }

	public bool WaitForCancellation { get; set; }

	/// <summary>An outcome that ends the run in place of an exit, or <see langword="null"/> for a program that exits with <see cref="ExitCode"/>.</summary>
	public ProcessRunOutcome? EndsWith { get; set; }

	/// <summary>Whether the lines are written from several threads at once, as the two streams of a real program are.</summary>
	public bool Concurrent { get; set; }

	/// <summary>The error that the system gives when the program cannot be started, or <see langword="null"/> for a program that starts.</summary>
	public Win32Exception? StartFailure { get; set; }

	public ProcessRunRequest? Request { get; private set; }

	public string? ArgumentFileContent { get; private set; }

	public int Runs { get; private set; }

	public FakeProcessRunner Writes(string line, bool isError = false)
	{
		_script.Add((line, isError));

		return this;
	}

	public ProcessRunResult Run(ProcessRunRequest request, CancellationToken cancellationToken = default)
		=> RunAsync(request, cancellationToken).GetAwaiter().GetResult();

	public async Task<ProcessRunResult> RunAsync(ProcessRunRequest request, CancellationToken cancellationToken = default)
	{
		Runs++;
		Request = request;

		if (request.ArgumentList.Count == 1 && File.Exists(request.ArgumentList[0]))
			ArgumentFileContent = File.ReadAllText(request.ArgumentList[0]);

		if (StartFailure is not null)
			return new ProcessRunResult { Outcome = ProcessRunOutcome.StartFailed, Exception = StartFailure };

		if (Concurrent)
		{
			_ = Parallel.ForEach(_script, line => Deliver(request, line));
		}
		else
		{
			foreach ((string, bool) line in _script)
				Deliver(request, line);
		}

		if (WaitForCancellation)
		{
			try
			{
				await Task.Delay(Timeout.Infinite, cancellationToken);
			}
			catch (OperationCanceledException)
			{
				return new ProcessRunResult { Outcome = ProcessRunOutcome.Canceled };
			}
		}

		if (EndsWith is { } outcome)
			return new ProcessRunResult { Outcome = outcome };

		return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited, ExitCode = ExitCode };
	}

	private static void Deliver(ProcessRunRequest request, (string Line, bool IsError) entry)
		=> (entry.IsError ? request.StandardErrorLineReceived : request.StandardOutputLineReceived)?.Invoke(entry.Line);
}
