using IrisScript;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Builds a TRNG script in process with IrisScript: from the script folder of the project straight into the engine
/// folder, with structured problems and no external process or log file.
/// </summary>
/// <remarks>
/// The compiler publishes <c>Script.dat</c> and the main language file itself and replaces the outputs only when the build
/// succeeds, so a failed build leaves the previous files in place.
/// <para>
/// The build runs on a thread-pool thread and reads the saved files, so the ranges of its problems are read against the file as the compiler read
/// it and the editor decodes it by default (UTF-8 without a byte-order mark shows as UTF-8). The text of an editor that reopened a file in another
/// encoding belongs to the UI thread, which the builder cannot reach cheaply; the problems of the project diagnostics, which see the open texts,
/// are exact for such a file.
/// </para>
/// </remarks>
public sealed class NgScripterBuilder : IScriptBuilder
{
	private readonly ScriptWorkspace _workspace;
	private readonly IrisScriptOptions _options;
	private readonly ILogger _logger;

	/// <summary>
	/// Initializes a new instance of the <see cref="NgScripterBuilder"/> class.
	/// </summary>
	/// <param name="workspace">The workspace to build.</param>
	/// <param name="options">The options of the IrisScript binding, or <see langword="null"/> for the defaults.</param>
	/// <param name="logger">The logger, or <see langword="null"/> to log nothing.</param>
	public NgScripterBuilder(ScriptWorkspace workspace, IrisScriptOptions? options = null, ILogger? logger = null)
	{
		_workspace = workspace;
		_options = options ?? new IrisScriptOptions();
		_logger = logger ?? NullLogger.Instance;
	}

	/// <summary>
	/// Compiles the script on a thread-pool thread.
	/// </summary>
	/// <param name="request">The request; the builder runs the whole project whatever triggered it.</param>
	/// <param name="progress">Receives the log lines of the compiler as it produces them.</param>
	/// <param name="cancellationToken">A token that cancels the build before the outputs are published.</param>
	/// <returns>
	/// The outcome of the build with one problem for each diagnostic of the compiler, and the published files as output lines.
	/// </returns>
	/// <exception cref="OperationCanceledException">The build was canceled.</exception>
	public Task<ScriptBuildResult> BuildAsync(ScriptBuildRequest request, IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
		=> Task.Run(() => Build(progress, cancellationToken), cancellationToken);

	private ScriptBuildResult Build(IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
	{
		var stopwatch = Stopwatch.StartNew();
		IrisScriptCompilerOptions options = NgScripterOptionsBuilder.Create(_workspace, _options);

		var compiler = new IrisScriptCompiler { ConciseLogging = true };

		compiler.LogEntryProduced += (_, e) => progress.Report(new ScriptBuildOutputLine(e.Entry.FormattedMessage, ToSeverity(e.Entry.Severity), e.Entry.SourceFile, e.Entry.LineNumber));

		CompileResult result = compiler.Compile(options, cancellationToken);

		foreach (string publishedFile in result.PublishedFiles)
			progress.Report(new ScriptBuildOutputLine($"Published {publishedFile}", OutputFile: publishedFile));

		_logger.LogDebug("IrisScript build finished: success {Success}, {Count} diagnostics.", result.Success, result.Diagnostics.Count);

		var texts = new NgScripterTextCache();
		List<ScriptProblem> problems = [.. result.Diagnostics.Select(diagnostic => NgScripterDiagnosticMapper.ToProblem(diagnostic, texts.Get(diagnostic.SourceFile)))];

		return new ScriptBuildResult(result.Success, problems, stopwatch.Elapsed);
	}

	private static CodeKitSeverity ToSeverity(LogSeverity severity) => severity switch
	{
		LogSeverity.Error => CodeKitSeverity.Error,
		LogSeverity.Warning => CodeKitSeverity.Warning,
		_ => CodeKitSeverity.Information
	};
}
