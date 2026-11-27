using TombIDE.Core.Processes;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// A process runner that starts nothing: it records the request, reads the file that the program is given while it "runs", writes the lines of the script and ends with an exit
/// code, or waits until it is canceled.
/// </summary>
internal sealed class FakeProcessRunner : IProcessRunner
{
	private readonly List<ProcessLine> _script = [];

	public int ExitCode { get; set; }

	public bool WaitForCancellation { get; set; }

	/// <summary>Whether the lines are written from several threads at once, as the two streams of a real program are.</summary>
	public bool Concurrent { get; set; }

	public Exception? Throws { get; set; }

	public ProcessRequest? Request { get; private set; }

	public string? ArgumentFileContent { get; private set; }

	public int Runs { get; private set; }

	public FakeProcessRunner Writes(string line, bool isError = false)
	{
		_script.Add(new ProcessLine(line, isError));

		return this;
	}

	public async Task<int> RunAsync(ProcessRequest request, IProgress<ProcessLine> output, CancellationToken cancellationToken = default)
	{
		Runs++;
		Request = request;

		if (request.Arguments.Count == 1 && File.Exists(request.Arguments[0]))
			ArgumentFileContent = File.ReadAllText(request.Arguments[0]);

		if (Throws is not null)
			throw Throws;

		if (Concurrent)
		{
			_ = Parallel.ForEach(_script, line => output.Report(line));
		}
		else
		{
			foreach (ProcessLine line in _script)
				output.Report(line);
		}

		if (WaitForCancellation)
			await Task.Delay(Timeout.Infinite, cancellationToken);

		return ExitCode;
	}
}
