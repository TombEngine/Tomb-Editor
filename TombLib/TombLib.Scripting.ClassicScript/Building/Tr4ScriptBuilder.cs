using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Subprocess;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;
using TombLib.Scripting.ClassicScript.Compilers;
using TombLib.Scripting.IO;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// Builds a TR4 script with the DOS script compiler, which runs in DOSBox.
/// </summary>
/// <remarks>
/// The compiler reports nothing but a text log, so the build succeeds when a fresh <c>Script.dat</c> reaches the engine
/// folder, and the log lines are passed through as they are.
/// </remarks>
public sealed class Tr4ScriptBuilder : IScriptBuilder
{
	private const string Source = "TR4 script compiler";

	private readonly ScriptWorkspace _workspace;
	private readonly ILogger _logger;
	private readonly ClassicScriptCompilerPaths _paths;
	private readonly IProcessRunner _processRunner;

	/// <summary>
	/// Initializes a new instance of the <see cref="Tr4ScriptBuilder"/> class.
	/// </summary>
	/// <param name="workspace">The workspace to build.</param>
	/// <param name="logger">The logger, or <see langword="null"/> to log nothing.</param>
	public Tr4ScriptBuilder(ScriptWorkspace workspace, ILogger? logger = null)
		: this(workspace, new ClassicScriptCompilerPaths(workspace.Resources.ProgramDirectory), new ProcessRunner(), logger)
	{
	}

	internal Tr4ScriptBuilder(ScriptWorkspace workspace, ClassicScriptCompilerPaths paths, IProcessRunner processRunner, ILogger? logger = null)
	{
		_workspace = workspace;
		_paths = paths;
		_processRunner = processRunner;
		_logger = logger ?? NullLogger.Instance;
	}

	/// <summary>
	/// Compiles the script on a thread-pool thread.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="progress">Receives the lines of the compiler log once the compiler has finished.</param>
	/// <param name="cancellationToken">A token that cancels the build before it starts.</param>
	/// <returns>
	/// The outcome of the build. A build that produced no <c>Script.dat</c>, or that could not run, has one error problem.
	/// </returns>
	public Task<ScriptBuildResult> BuildAsync(ScriptBuildRequest request, IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
		=> Task.Run(() => Build(progress, cancellationToken), cancellationToken);

	private ScriptBuildResult Build(IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		DateTime startedUtc = DateTime.UtcNow;
		string log;

		try
		{
			log = TR4Compiler.CompileCore(NgScripterOptionsBuilder.GetScriptFolder(_workspace), _workspace.EngineFolder, _paths, _processRunner);
		}
		catch (ScriptEncodingException exception)
		{
			_logger.LogWarning(exception, "A script file holds a character that Windows-1252 lacks.");

			return new ScriptBuildResult(false, [ScriptEncodingProblem.Create(exception, Source)], DateTime.UtcNow - startedUtc);
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
		{
			_logger.LogWarning(exception, "The TR4 script build could not run.");

			return new ScriptBuildResult(false, [new ScriptProblem(null, null, CodeKitSeverity.Error, exception.Message, Source)], DateTime.UtcNow - startedUtc);
		}

		TimeSpan elapsed = DateTime.UtcNow - startedUtc;

		foreach (string line in log.Split(["\r\n", "\n"], StringSplitOptions.None))
			progress.Report(new ScriptBuildOutputLine(line));

		// The compiler copies its Script.dat with its own timestamp, which is a few seconds old at most when it is fresh.
		string scriptDat = Path.Combine(_workspace.EngineFolder, "Script.dat");
		bool succeeded = File.Exists(scriptDat) && File.GetLastWriteTimeUtc(scriptDat) >= startedUtc.AddSeconds(-5);

		ScriptProblem[] problems = succeeded
			? []
			: [new ScriptProblem(null, null, CodeKitSeverity.Error, "The TR4 script compiler produced no Script.dat. See the compiler output.", Source)];

		return new ScriptBuildResult(succeeded, problems, elapsed);
	}
}
