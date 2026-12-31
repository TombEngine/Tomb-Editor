using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Subprocess;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;
using TombLib.Scripting.IrisScript.Compilers;
using TombLib.Scripting.IO;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Builds a TRNG script with the NG Center compiler (<c>NGC.exe</c>), the way earlier TombIDE releases did: the script folder
/// is copied into the virtual game engine folder, NG Center runs, and its <c>LastCompilerLog.txt</c> is read.
/// </summary>
/// <remarks>
/// This builder is an opt-in alternative to the IrisScript builder, chosen by a build-only option. It never feeds the live diagnostics,
/// and a build with it cannot run on save.
/// </remarks>
public sealed class NgCenterBuilder : IScriptBuilder
{
	private const string ErrorPrefix = "ERROR:";
	private const string WarningPrefix = "WARNING:";
	private const string Source = "NG Center";

	private readonly ScriptWorkspace _workspace;
	private readonly bool _useNewIncludeMethod;
	private readonly ILogger _logger;
	private readonly IrisScriptCompilerPaths _paths;
	private readonly IProcessRunner _processRunner;
	private readonly Func<NgCenterSetupException, string>? _describeSetupProblem;

	/// <summary>
	/// Initializes a new instance of the <see cref="NgCenterBuilder"/> class.
	/// </summary>
	/// <param name="workspace">The workspace to build.</param>
	/// <param name="useNewIncludeMethod">Whether NG Center merges the <c>#INCLUDE</c> files before it compiles ("Use New #INCLUDE Method").</param>
	/// <param name="logger">The logger, or <see langword="null"/> to log nothing.</param>
	/// <param name="describeSetupProblem">Makes the sentence for an install that NG Center cannot work in (in the language of the host), or <see langword="null"/> for the English message of the exception.</param>
	public NgCenterBuilder(ScriptWorkspace workspace, bool useNewIncludeMethod, ILogger? logger = null, Func<NgCenterSetupException, string>? describeSetupProblem = null)
		: this(workspace, useNewIncludeMethod, new IrisScriptCompilerPaths(workspace.Resources.ProgramDirectory), new ProcessRunner(), logger, describeSetupProblem)
	{ }

	internal NgCenterBuilder(
		ScriptWorkspace workspace,
		bool useNewIncludeMethod,
		IrisScriptCompilerPaths paths,
		IProcessRunner processRunner,
		ILogger? logger = null,
		Func<NgCenterSetupException, string>? describeSetupProblem = null)
	{
		_workspace = workspace;
		_useNewIncludeMethod = useNewIncludeMethod;
		_paths = paths;
		_processRunner = processRunner;
		_logger = logger ?? NullLogger.Instance;
		_describeSetupProblem = describeSetupProblem;
	}

	/// <summary>
	/// Compiles the script on a thread-pool thread.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="progress">Receives the lines of the compiler log once NG Center has finished.</param>
	/// <param name="cancellationToken">A token that cancels the build before it starts.</param>
	/// <returns>
	/// The outcome of the build, with a problem for each <c>ERROR:</c> and <c>WARNING:</c> line of the log. A failure to run NG
	/// Center is a failed build with one problem, not an exception.
	/// </returns>
	public Task<ScriptBuildResult> BuildAsync(ScriptBuildRequest request, IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
		=> Task.Run(() => Build(progress, cancellationToken), cancellationToken);

	private ScriptBuildResult Build(IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		var stopwatch = Stopwatch.StartNew();

		// NG Center works inside one folder of the IDE, shared by every project and every process of the installation: one build runs there at a time, and the turn lasts until the log is read.
		using IDisposable turn = NgCenterGate.Enter(_paths.InternalNGCDirectory, cancellationToken);

		bool succeeded;

		try
		{
			NGCompiler.ThrowIfLibrariesNotRegistered(NGCompiler.AreLibrariesRegistered(_paths, _processRunner, _logger));

			// The plugin scripts that NG Center finds next to itself are those of this project, not of the project that deployed last.
			_ = PluginScriptStaging.Stage(_workspace.PluginsFolder, _paths.InternalNGCDirectory, _logger);

			succeeded = NGCompiler.CompileCore(
				_workspace.GetBindingRoot(IrisScriptIds.Language),
				_workspace.EngineFolder,
				_useNewIncludeMethod,
				_paths,
				_processRunner,
				_logger);
		}
		catch (ScriptEncodingException exception)
		{
			_logger.LogWarning(exception, "A script file holds a character that Windows-1252 lacks.");

			return new ScriptBuildResult(false, [ScriptEncodingProblem.Create(exception, Source)], stopwatch.Elapsed);
		}
		catch (NgCenterSetupException exception)
		{
			// NG Center cannot work in this install: the build says so on its own output, as an error line, in the language of the host.
			_logger.LogWarning(exception, "NG Center cannot work in this install ({Problem}).", exception.Problem);

			string message = _describeSetupProblem?.Invoke(exception) ?? exception.Message;

			progress.Report(new ScriptBuildOutputLine(ErrorPrefix + " " + message, CodeKitSeverity.Error));

			return new ScriptBuildResult(false, [new ScriptProblem(null, null, CodeKitSeverity.Error, message, Source)], stopwatch.Elapsed);
		}
		catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
		{
			_logger.LogWarning(exception, "The NG Center build could not run.");

			return new ScriptBuildResult(false, [new ScriptProblem(null, null, CodeKitSeverity.Error, exception.Message, Source)], stopwatch.Elapsed);
		}

		List<ScriptProblem> problems = ReadLog(progress);

		// The verdict (an "ERROR:" anywhere in a line, or no Script.dat) and the problems (lines that start with a prefix) use
		// different rules, so a failed build can have no problem; it still needs one to show.
		if (!succeeded && problems.Count == 0)
			problems.Add(new ScriptProblem(null, null, CodeKitSeverity.Error, "NG Center failed to compile the script. See the compiler output.", Source));

		return new ScriptBuildResult(succeeded, problems, stopwatch.Elapsed);
	}

	private List<ScriptProblem> ReadLog(IProgress<ScriptBuildOutputLine> progress)
	{
		var problems = new List<ScriptProblem>();
		string logFilePath = Path.Combine(_paths.VGEDirectory, "LastCompilerLog.txt");

		if (!File.Exists(logFilePath))
			return problems;

		foreach (string line in File.ReadAllLines(logFilePath))
		{
			if (line.StartsWith(ErrorPrefix, StringComparison.Ordinal))
			{
				progress.Report(new ScriptBuildOutputLine(line, CodeKitSeverity.Error));
				problems.Add(new ScriptProblem(null, null, CodeKitSeverity.Error, line[ErrorPrefix.Length..].Trim(), Source));
			}
			else if (line.StartsWith(WarningPrefix, StringComparison.Ordinal))
			{
				progress.Report(new ScriptBuildOutputLine(line, CodeKitSeverity.Warning));
				problems.Add(new ScriptProblem(null, null, CodeKitSeverity.Warning, line[WarningPrefix.Length..].Trim(), Source));
			}
			else
			{
				progress.Report(new ScriptBuildOutputLine(line));
			}
		}

		return problems;
	}
}
