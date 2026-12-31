using Nickelony.Toolkit.Subprocess;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Processes;

namespace TombIDE.Core.Build;

/// <summary>
/// Runs the batch mode of Tomb Editor. A build writes a batch list file with a name of its own, starts <c>TombEditor.exe</c> with the file as its only argument, reads its standard
/// output as <see cref="BuildOutputParser"/> says, and gives the exit code its meaning (<see cref="BatchExitCodes"/>).
/// </summary>
public sealed class BuildService : IBuildService
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly BuildServiceOptions _options;
	private readonly IProcessRunner _runner;

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="options">Where Tomb Editor is and where the batch lists go.</param>
	/// <param name="runner">Starts Tomb Editor.</param>
	public BuildService(BuildServiceOptions options, IProcessRunner runner)
	{
		_options = options;
		_runner = runner;
	}

	/// <inheritdoc/>
	public async Task<BuildResult> BuildAsync(BuildRequest request, IProgress<BuildEvent>? progress = null, CancellationToken cancellationToken = default)
	{
		if (request.Prj2Files.Count == 0)
			return Stopped(BuildOutcome.NothingToBuild, "The request has no level to build.");

		if (!File.Exists(_options.TombEditorPath))
			return Stopped(BuildOutcome.EditorUnavailable, "Tomb Editor is not at '" + _options.TombEditorPath + "'.");

		if (cancellationToken.IsCancellationRequested)
			return Stopped(BuildOutcome.Canceled, null);

		string listFile = Path.Combine(_options.TemporaryDirectory, "tide_batch_" + Guid.NewGuid().ToString("N") + ".xml");

		try
		{
			request.Write(listFile);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			s_logger.Error(exception, "The batch list \"" + listFile + "\" cannot be written.");

			return Stopped(BuildOutcome.EditorUnavailable, "The batch list cannot be written: " + exception.Message);
		}

		var collector = new BuildCollector(progress);

		try
		{
			var processRequest = new ProcessRunRequest
			{
				FileName = _options.TombEditorPath,
				ArgumentList = [listFile],
				WorkingDirectory = Path.GetDirectoryName(_options.TombEditorPath),
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				StandardOutputEncoding = Encoding.UTF8,
				StandardErrorEncoding = Encoding.UTF8,

				// The two streams are read on two threads, and the collector takes them one at a time.
				StandardOutputLineReceived = line => collector.Report(line, isError: false),
				StandardErrorLineReceived = line => collector.Report(line, isError: true)
			};

			ProcessRunResult result = await _runner.RunAsync(processRequest, cancellationToken).ConfigureAwait(false);

			return result switch
			{
				{ Outcome: ProcessRunOutcome.Exited, ExitCode: { } exitCode } => collector.ToResult(exitCode),
				{ Outcome: ProcessRunOutcome.StartFailed } => StartFailed(result.Exception),
				{ Outcome: ProcessRunOutcome.Canceled or ProcessRunOutcome.CanceledBeforeStart } => collector.ToCanceledResult(),

				// The enum can grow, and the other outcomes (no handle, a timeout that no request here sets) are not a normal exit: the run did not end the way a build does.
				_ => UnknownOutcome(result, collector)
			};
		}
		finally
		{
			// Tomb Editor deletes the list when it has finished; a build that was killed or that did not start leaves it.
			DeleteQuietly(listFile);
		}
	}

	private static BuildResult UnknownOutcome(ProcessRunResult result, BuildCollector collector)
	{
		s_logger.Error(result.Exception, "Tomb Editor ended with the outcome " + result.Outcome + ", which a build does not expect.");

		return collector.ToUnexpectedResult("Tomb Editor ended in a way that was not expected (" + result.Outcome + ")" + (result.Exception is { } exception ? ": " + exception.Message : "."));
	}

	private BuildResult StartFailed(Exception? failure)
	{
		var exception = new ProcessStartException(_options.TombEditorPath, failure ?? new InvalidOperationException("The process did not start."));

		s_logger.Error(exception, "Tomb Editor cannot be started.");

		return Stopped(BuildOutcome.EditorUnavailable, exception.Message);
	}

	private static BuildResult Stopped(BuildOutcome outcome, string? message)
		=> new(outcome, ExitCode: null, [], message);

	private static void DeleteQuietly(string file)
	{
		try
		{
			File.Delete(file);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The batch list \"" + file + "\" could not be deleted.");
		}
	}

	// Reads the lines of the program, gives the events on, and keeps what the result needs.
	private sealed class BuildCollector
	{
		private readonly object _gate = new();
		private readonly IProgress<BuildEvent>? _progress;
		private readonly Dictionary<int, string> _paths = [];
		private readonly Dictionary<int, List<string>> _warnings = [];
		private readonly List<LevelBuildResult> _levels = [];
		private BuildErrorReported? _error;
		private BuildEnded? _ended;

		public BuildCollector(IProgress<BuildEvent>? progress)
			=> _progress = progress;

		public void Report(string line, bool isError)
		{
			// The two streams are read on two threads.
			lock (_gate)
			{
				ReportCore(line, isError);
			}
		}

		private void ReportCore(string line, bool isError)
		{
			BuildEvent buildEvent = BuildOutputParser.Parse(line, isError);

			switch (buildEvent)
			{
				case LevelBuildStarted started:
					_paths[started.Index] = started.Prj2Path;
					break;
				case BuildNote { IsWarning: true } note:
					AddWarning(note.Index, note.Text);
					break;
				case LevelBuildFinished finished:
					_levels.Add(ToLevelResult(finished));
					break;
				case BuildErrorReported error:
					_error = error;
					break;
				case BuildEnded ended:
					_ended = ended;
					break;
			}

			_progress?.Report(buildEvent);
		}

		public BuildResult ToResult(int exitCode)
		{
			lock (_gate)
			{
				return ToResultCore(exitCode);
			}
		}

		private BuildResult ToResultCore(int exitCode)
		{
			BuildOutcome outcome = exitCode switch
			{
				BatchExitCodes.Success => _ended is null ? BuildOutcome.Crashed : BuildOutcome.Succeeded,
				BatchExitCodes.BuildFailed => BuildOutcome.LevelsFailed,
				BatchExitCodes.Canceled => BuildOutcome.Canceled,
				BatchExitCodes.InvalidArguments => BuildOutcome.InvalidArguments,
				BatchExitCodes.StartupFailed => BuildOutcome.StartupFailed,
				BatchExitCodes.UnexpectedError => BuildOutcome.UnexpectedError,
				_ => BuildOutcome.Crashed
			};

			string? message = _error?.Text ?? (outcome == BuildOutcome.Crashed ? "Tomb Editor ended with exit code " + exitCode + " and did not finish its report." : null);

			return new(outcome, exitCode, [.. _levels], message);
		}

		public BuildResult ToUnexpectedResult(string message)
		{
			lock (_gate)
			{
				return new(BuildOutcome.UnexpectedError, ExitCode: null, [.. _levels], _error?.Text ?? message);
			}
		}

		public BuildResult ToCanceledResult()
		{
			lock (_gate)
			{
				return new(BuildOutcome.Canceled, ExitCode: null, [.. _levels], null);
			}
		}

		private void AddWarning(int index, string text)
		{
			if (!_warnings.TryGetValue(index, out List<string>? list))
				_warnings[index] = list = [];

			list.Add(text);
		}

		private LevelBuildResult ToLevelResult(LevelBuildFinished finished)
			=> new(
				finished.Index,
				_paths.GetValueOrDefault(finished.Index, string.Empty),
				finished.Status,
				finished.Reason,
				finished.OutputPath,
				finished.Text.Length == 0 ? null : finished.Text,
				_warnings.TryGetValue(finished.Index, out List<string>? warnings) ? [.. warnings] : []);
	}
}
