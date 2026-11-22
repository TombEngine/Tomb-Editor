using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;
using TombLib.Scripting.IO;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;
using TRNGScriptCompiler;

namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// Builds a TRNG script in process with NG_Scripter.NET: from the script folder of the project straight into the engine
/// folder, with structured problems and no external process or log file.
/// </summary>
/// <remarks>
/// The compiler publishes <c>Script.dat</c> and the main language file itself and replaces the outputs only when the build
/// succeeds, so a failed build leaves the previous files in place.
/// </remarks>
public sealed class NgScripterBuilder : IScriptBuilder
{
	private readonly ScriptWorkspace _workspace;
	private readonly ClassicScriptOptions _options;
	private readonly ILogger _logger;

	/// <summary>
	/// Initializes a new instance of the <see cref="NgScripterBuilder"/> class.
	/// </summary>
	/// <param name="workspace">The workspace to build.</param>
	/// <param name="options">The options of the ClassicScript binding, or <see langword="null"/> for the defaults.</param>
	/// <param name="logger">The logger, or <see langword="null"/> to log nothing.</param>
	public NgScripterBuilder(ScriptWorkspace workspace, ClassicScriptOptions? options = null, ILogger? logger = null)
	{
		_workspace = workspace;
		_options = options ?? new ClassicScriptOptions();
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
		TRNGCompilerOptions options = NgScripterOptionsBuilder.Create(_workspace, _options);

		var compiler = new TRNGCompiler { ConciseLogging = true };

		compiler.LogEntryProduced += (_, e) => progress.Report(new ScriptBuildOutputLine(e.Entry.FormattedMessage, ToSeverity(e.Entry.Severity)));

		CompileResult result = compiler.Compile(options, cancellationToken);

		foreach (string publishedFile in result.PublishedFiles)
			progress.Report(new ScriptBuildOutputLine($"Published {publishedFile}"));

		_logger.LogDebug("NG_Scripter.NET build finished: success {Success}, {Count} diagnostics.", result.Success, result.Diagnostics.Count);

		var texts = new Dictionary<string, ITextSnapshot?>(StringComparer.OrdinalIgnoreCase);
		List<ScriptProblem> problems = [.. result.Diagnostics.Select(diagnostic => NgScripterDiagnosticMapper.ToProblem(diagnostic, ReadText(texts, diagnostic.SourceFile)))];

		return new ScriptBuildResult(result.Success, problems, stopwatch.Elapsed);
	}

	private static CodeKitSeverity ToSeverity(LogSeverity severity) => severity switch
	{
		LogSeverity.Error => CodeKitSeverity.Error,
		LogSeverity.Warning => CodeKitSeverity.Warning,
		_ => CodeKitSeverity.Information
	};

	// A source file the compiler read is a script or language file; those are Windows-1252 text.
	private static ITextSnapshot? ReadText(Dictionary<string, ITextSnapshot?> cache, string? filePath)
	{
		if (filePath is null)
			return null;

		if (cache.TryGetValue(filePath, out ITextSnapshot? text))
			return text;

		try
		{
			text = new StringTextSnapshot(File.ReadAllText(filePath, ScriptEncodings.Windows1252));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A diagnostic keeps its line and column when the file cannot be read for a precise range.
			text = null;
		}

		cache[filePath] = text;

		return text;
	}
}
