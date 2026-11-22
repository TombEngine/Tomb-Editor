using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;
using TombLib.Scripting.IO;
using TombLib.Scripting.Languages;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;
using NgDiagnosticsProvider = TRNGScriptCompiler.Hosting.IDiagnosticsProvider;
using TRNGScriptCompiler;
using TRNGScriptCompiler.Hosting;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// Analyzes a whole TRNG project with NG_Scripter.NET after each edit settles and publishes the result per file, for the
/// squiggles of open documents and for the Problems list of unopened ones.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>
/// The host reports a change of any document with <see cref="HandleProjectChanged"/> and once when the project opens (the
/// warm-up run). A change waits for the settle delay of the source, supersedes the analysis in flight, and a stale or canceled
/// result is dropped; the settle, cancellation and per-document difference logic are those of <see cref="ProjectDiagnosticsSource"/>.
/// </description></item>
/// <item><description>
/// The open buffers go to the compiler as the overlay, so unsaved edits are analyzed. Files that are not open are read by the
/// compiler from disk. Text that the source reads from disk for a range is decoded as Windows-1252.
/// </description></item>
/// <item><description>
/// A diagnostic with a file and a line marks that line (the whole line when its column and length are <c>0</c>). A diagnostic
/// with no file or no line is a project-level problem in <see cref="ProjectProblems"/>, without a squiggle. Each carries the stable code
/// of the language service. The compiler stops at its first parse error and hides every other diagnostic; when the language service
/// reports that the analysis stopped, the project problems say where, instead of reading the missing problems as none. They are posted
/// only for a run that no later change superseded.
/// </description></item>
/// <item><description>
/// Create the source on the dispatcher thread and call <see cref="HandleProjectChanged"/> and <see cref="Dispose"/> from it.
/// </description></item>
/// </list>
/// The diagnostics are the compiler's whichever compiler builds the project; the TR4 dialect has its own provider.
/// </remarks>
public sealed class NgScripterDiagnosticsSource : IDiagnosticsSource, IWorkspaceDiagnosticsSource, IDisposable, IAsyncDisposable
{
	private static readonly DocumentIdentityPolicy s_identity = new() { FileDefault = LocalPathComparisonPolicy.CaseInsensitive };

	/// <summary>
	/// Gets the options of the project source when the caller passes none: a settle delay of 200 ms, the value measured for the
	/// compiler (a warm run takes 5 to 29 ms), where the project source itself defaults to 500 ms.
	/// </summary>
	public static ProjectDiagnosticsSourceOptions DefaultSourceOptions { get; } = ProjectDiagnosticsSourceOptions.Default with { SettleDelay = TimeSpan.FromMilliseconds(200.0) };

	private readonly Func<TRNGCompilerOptions> _createOptions;
	private readonly Func<IReadOnlyDictionary<string, string>> _getOpenBuffers;
	private readonly NgDiagnosticsProvider _provider;
	private readonly IUiDispatcher _dispatcher;
	private readonly ILogger _logger;
	private readonly ProjectDiagnosticsSource _source;

	// The open documents of the analysis that is current; it only decides which files the workspace read skips.
	private volatile HashSet<string> _openPaths = new(StringComparer.OrdinalIgnoreCase);
	private volatile IReadOnlyList<ScriptProblem> _projectProblems = [];

	// Counts the changes reported to the source, so a run that a later change superseded publishes no project problems (CodeKit drops its
	// per-document results in that case).
	private int _changes;

	/// <summary>
	/// Initializes a new instance of the <see cref="NgScripterDiagnosticsSource"/> class.
	/// </summary>
	/// <param name="workspace">The workspace to analyze.</param>
	/// <param name="options">The options of the ClassicScript binding, or <see langword="null"/> for the defaults.</param>
	/// <param name="getOpenBuffers">
	/// Gets the unsaved text of the open documents, keyed by full path, on the dispatcher thread; open documents that equal their
	/// file may be left out.
	/// </param>
	/// <param name="dispatcher">The dispatcher of the thread that creates the source.</param>
	/// <param name="logger">The logger, or <see langword="null"/> to log nothing.</param>
	/// <param name="sourceOptions">The options of the project source, or <see langword="null"/> for <see cref="DefaultSourceOptions"/> (a settle delay of 200 ms).</param>
	public NgScripterDiagnosticsSource(
		ScriptWorkspace workspace,
		ClassicScriptOptions? options,
		Func<IReadOnlyDictionary<string, string>> getOpenBuffers,
		IUiDispatcher dispatcher,
		ILogger? logger = null,
		ProjectDiagnosticsSourceOptions? sourceOptions = null)
		: this(() => NgScripterOptionsBuilder.Create(workspace, options), getOpenBuffers, new CompilationHost(), dispatcher, logger, sourceOptions)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="NgScripterDiagnosticsSource"/> class for one language binding.
	/// </summary>
	/// <param name="binding">What the binding sees: the folders, the binding root, the resource locator and the logger.</param>
	/// <param name="options">The options of the ClassicScript binding, or <see langword="null"/> for the defaults.</param>
	/// <param name="getOpenBuffers">
	/// Gets the unsaved text of the open documents, keyed by full path, on the dispatcher thread; open documents that equal their
	/// file may be left out.
	/// </param>
	/// <param name="dispatcher">The dispatcher of the thread that creates the source.</param>
	/// <param name="sourceOptions">The options of the project source, or <see langword="null"/> for <see cref="DefaultSourceOptions"/> (a settle delay of 200 ms).</param>
	public NgScripterDiagnosticsSource(
		LanguageBindingContext binding,
		ClassicScriptOptions? options,
		Func<IReadOnlyDictionary<string, string>> getOpenBuffers,
		IUiDispatcher dispatcher,
		ProjectDiagnosticsSourceOptions? sourceOptions = null)
		: this(() => NgScripterOptionsBuilder.Create(binding, options), getOpenBuffers, new CompilationHost(), dispatcher, binding.Logger, sourceOptions)
	{ }

	internal NgScripterDiagnosticsSource(
		Func<TRNGCompilerOptions> createOptions,
		Func<IReadOnlyDictionary<string, string>> getOpenBuffers,
		NgDiagnosticsProvider provider,
		IUiDispatcher dispatcher,
		ILogger? logger = null,
		ProjectDiagnosticsSourceOptions? sourceOptions = null)
	{
		_createOptions = createOptions;
		_getOpenBuffers = getOpenBuffers;
		_provider = provider;
		_dispatcher = dispatcher;
		_logger = logger ?? NullLogger.Instance;

		_source = new ProjectDiagnosticsSource(
			new ProjectDiagnosticsSourceHooks(AnalyzeAsync, ReadTextAsync),
			s_identity,
			dispatcher,
			sourceOptions ?? DefaultSourceOptions,
			_logger);
	}

	/// <inheritdoc/>
	public event EventHandler<DiagnosticsUpdatedEventArgs>? DiagnosticsUpdated
	{
		add => _source.DiagnosticsUpdated += value;
		remove => _source.DiagnosticsUpdated -= value;
	}

	/// <inheritdoc/>
	public event EventHandler<WorkspaceDiagnosticsUpdatedEventArgs>? WorkspaceDiagnosticsUpdated
	{
		add => _source.WorkspaceDiagnosticsUpdated += value;
		remove => _source.WorkspaceDiagnosticsUpdated -= value;
	}

	/// <summary>
	/// Occurs on the dispatcher thread after an analysis changed <see cref="ProjectProblems"/>.
	/// </summary>
	public event EventHandler? ProjectProblemsChanged;

	/// <summary>
	/// Gets the problems of the last analysis that belong to the project and not to a line: diagnostics without a file or a line,
	/// and the note that the analysis stopped at its first error.
	/// </summary>
	public IReadOnlyList<ScriptProblem> ProjectProblems => _projectProblems;

	/// <inheritdoc/>
	public DiagnosticsSnapshot GetDiagnostics(DocumentUri documentUri)
		=> _source.GetDiagnostics(documentUri);

	/// <inheritdoc/>
	public IReadOnlyDictionary<DocumentUri, IReadOnlyList<WorkspaceDiagnostic>> GetWorkspaceDiagnostics()
		=> _source.GetWorkspaceDiagnostics();

	/// <summary>
	/// Reports a change of any document of the project, or the opening of the project, and so schedules an analysis.
	/// </summary>
	public void HandleProjectChanged()
	{
		Interlocked.Increment(ref _changes);

		_source.HandleProjectChanged();
	}

	/// <summary>
	/// Cancels the analyses and releases the compiler host. Call it on the dispatcher thread.
	/// </summary>
	public void Dispose()
	{
		_source.Dispose();
		(_provider as IDisposable)?.Dispose();
	}

	/// <summary>
	/// Cancels the analyses, waits for the one that was running, and releases the compiler host.
	/// </summary>
	/// <returns>A task that completes when no analysis is left.</returns>
	/// <remarks>
	/// May be called from any thread: the source is disposed on its dispatcher thread, as the project source requires, so the
	/// feature set that owns it can dispose it from wherever the application closes the workspace.
	/// </remarks>
	public async ValueTask DisposeAsync()
	{
		ValueTask pending = default;

		await _dispatcher.InvokeAsync(() => pending = _source.DisposeAsync()).ConfigureAwait(false);
		await pending.ConfigureAwait(false);

		(_provider as IDisposable)?.Dispose();
	}

	/// <summary>
	/// Describes an analysis that stopped at its first error, from the stopped state of the language service.
	/// </summary>
	/// <param name="result">The result of the analysis.</param>
	/// <returns>The note, or <see langword="null"/> when the analysis ran on to the composition or stopped at no error.</returns>
	internal static ScriptProblem? CreateStoppedNote(DiagnosticsResult result)
	{
		if (GetStoppedAt(ClassicScriptAnalysis.From(result)) is not { } stop)
			return null;

		// A stop that has a location is a squiggle in that file; one that has none is already a project problem of its own, so the note does
		// not repeat its message.
		string message = stop is { SourceFile: { } sourceFile, LineNumber: { } lineNumber }
			? $"Analysis stopped at {Path.GetFileName(sourceFile)}, line {lineNumber}; other problems are hidden."
			: "Analysis stopped at the error above; other problems are hidden.";

		return new ScriptProblem(stop.SourceFile, null, CodeKitSeverity.Information, message, NgScripterDiagnosticMapper.SourceName, NgScripterDiagnosticMapper.GetCode(stop));
	}

	// TODO(phase 2 follow-ups, "compiler-emitted codes", T48): the stop is a coded diagnostic of the language service today; when the compiler emits
	// the codes itself, StoppedAt is the diagnostic and this reads analysis.StoppedAt.
	private static CompilerDiagnostic? GetStoppedAt(ClassicScriptAnalysis analysis)
		=> analysis.StoppedAt?.Diagnostic;

	private async Task<IReadOnlyDictionary<DocumentUri, IReadOnlyList<Diagnostic>>> AnalyzeAsync(CancellationToken cancellationToken)
	{
		// The hook runs on the dispatcher thread: the buffers are read here, before the analysis moves to the thread pool, and the count of
		// changes is taken on the same turn as the generation of the project source, so both agree on what supersedes this run.
		var buffers = new Dictionary<string, string>(_getOpenBuffers(), StringComparer.OrdinalIgnoreCase);
		int changes = Volatile.Read(ref _changes);

		_openPaths = new HashSet<string>(buffers.Keys, StringComparer.OrdinalIgnoreCase);

		TRNGCompilerOptions options = _createOptions();
		DiagnosticsResult result = await _provider.GetDiagnosticsAsync(options, buffers, cancellationToken).ConfigureAwait(false);

		// A canceled result is not a failed analysis: it carries no diagnostics, so the source drops it and keeps the old ones.
		if (result.IsCanceled)
			throw new OperationCanceledException(cancellationToken);

		cancellationToken.ThrowIfCancellationRequested();

		var perFile = new Dictionary<DocumentUri, List<Diagnostic>>(s_identity.Comparer);
		var projectProblems = new List<ScriptProblem>();
		var texts = new NgScripterTextCache(buffers);

		foreach (CompilerDiagnostic diagnostic in result.Diagnostics)
		{
			if (diagnostic.SourceFile is not { } sourceFile || diagnostic.LineNumber is null)
			{
				projectProblems.Add(NgScripterDiagnosticMapper.ToProblem(diagnostic, null));
				continue;
			}

			ITextSnapshot? text = await texts.GetAsync(sourceFile, cancellationToken).ConfigureAwait(false);

			if (text is null || NgScripterDiagnosticMapper.ToDiagnostic(diagnostic, text) is not { } editorDiagnostic)
			{
				projectProblems.Add(NgScripterDiagnosticMapper.ToProblem(diagnostic, text));
				continue;
			}

			var documentUri = DocumentUri.FromLocalPath(sourceFile);

			if (!perFile.TryGetValue(documentUri, out List<Diagnostic>? list))
				perFile[documentUri] = list = [];

			list.Add(editorDiagnostic);
		}

		if (CreateStoppedNote(result) is { } stoppedNote)
			projectProblems.Add(stoppedNote);

		PublishProjectProblems(projectProblems, changes);

		return perFile.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<Diagnostic>)pair.Value, s_identity.Comparer);
	}

	// The problems are posted to the dispatcher with the results of the project source, and posted only for a run that no change superseded;
	// a change reported after this check but before the project source drops the run is the one case left, and the newer run overwrites the
	// problems in order (Phase 2 review #15).
	private void PublishProjectProblems(List<ScriptProblem> problems, int changes)
	{
		_dispatcher.Post(() =>
		{
			if (Volatile.Read(ref _changes) != changes || problems.SequenceEqual(_projectProblems))
				return;

			_projectProblems = problems;
			ProjectProblemsChanged?.Invoke(this, EventArgs.Empty);
		});
	}

	private async Task<string?> ReadTextAsync(DocumentUri documentUri, CancellationToken cancellationToken)
	{
		// Open documents get their diagnostics from the squiggle path, so the workspace list skips them.
		if (documentUri.LocalPath is not { } path || _openPaths.Contains(path))
			return null;

		try
		{
			return await File.ReadAllTextAsync(path, ScriptEncodings.Windows1252, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.LogDebug(exception, "The project diagnostics could not read '{Path}'.", path);

			return null;
		}
	}
}
