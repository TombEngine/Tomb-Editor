using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Scripting.Building;
using TombLib.Scripting.Profiles;
using StudioProblemCounts = TombIDE.ScriptingStudio.StatusBar.ProblemCounts;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// The problems of the project (plan T20, T47c): one <see cref="ProblemTracker"/> that every source of problems feeds, and the counts of the status bar.
/// </summary>
/// <remarks>
/// <para>
/// The sources are the diagnostics of the languages (any binding whose feature set has a diagnostics source or a workspace diagnostics source feeds the
/// tracker, whatever the language: open and unopened files alike), the project problems of a language (a problem that belongs to no line), and the
/// builders. Each source owns one list of the tracker, named by the source, so a new analysis of a source replaces its own list and nothing else. The
/// service belongs to the UI thread; a source that raises from a thread of its own (a language server) is marshalled to it here.
/// </para>
/// <para>
/// Diagnostics of a library file of a workspace (the API stubs of a project, for example the <c>.API</c> folder that a <c>.luarc.json</c> lists) are kept but listed only
/// while the file is open in an editor, never in the workspace list, which is what LuaLS and VS Code do. The module of the language says which files are library files
/// (<see cref="IStudioLanguageModule.GetLibraryFilter"/>); opening or closing such a file shows or hides its problems.
/// </para>
/// <para>
/// A file in a folder that the profile leaves out in full (the <c>Engine</c> folder of a TombEngine script folder, the engine's own Lua files) is treated the same way: it is
/// not the user's script, so the workspace list does not show its problems, and a file of it that the user opens has its own while it is open.
/// </para>
/// </remarks>
internal sealed class ProblemsService : IDisposable
{
	private readonly ScriptWorkspace _workspace;
	private readonly LanguageBindingRegistry _bindings;
	private readonly DocumentAccess _documents;
	private readonly StudioProblemCounts _counts;
	private readonly DocumentIdentityPolicy _identityPolicy;
	private readonly ILogger _logger;
	private readonly IUiDispatcher _dispatcher;
	private readonly Dictionary<ActiveBinding, BindingFeed> _feeds = [];

	private bool _isDisposed;
	private int _publishes;
	private long _publishedEntries;
	private long _publishTicks;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProblemsService"/> class and attaches to the bindings of the project.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="bindings">The language bindings, whose feature sets feed the tracker as they are created.</param>
	/// <param name="documents">The access to the text of the open documents, which gives a diagnostic its line.</param>
	/// <param name="counts">The counts of the status bar.</param>
	/// <param name="identityPolicy">The identity policy of the documents, so the tracker compares files as the store does.</param>
	/// <param name="logger">The logger.</param>
	/// <param name="dispatcher">The UI dispatcher, which the diagnostics that arrive from other threads are posted to.</param>
	public ProblemsService(ScriptWorkspace workspace, LanguageBindingRegistry bindings, DocumentAccess documents, StudioProblemCounts counts, DocumentIdentityPolicy identityPolicy, ILogger<ProblemsService> logger, IUiDispatcher dispatcher)
	{
		_dispatcher = dispatcher;
		_workspace = workspace;
		_bindings = bindings;
		_documents = documents;
		_counts = counts;
		_identityPolicy = identityPolicy;
		_logger = logger;

		Tracker = new ProblemTracker(new ProblemTrackerOptions { IdentityPolicy = identityPolicy });
		Tracker.Changed += HandleTrackerChanged;
		documents.OpenEditorsChanged += HandleOpenEditorsChanged;

		foreach (ActiveBinding binding in bindings.Bindings)
		{
			binding.FeaturesCreated += HandleFeaturesCreated;
			binding.FeaturesDisposing += HandleFeaturesDisposing;

			if (binding.HasFeatures)
				Attach(binding);
		}
	}

	/// <summary>
	/// Gets the tracker that holds the problems.
	/// </summary>
	public ProblemTracker Tracker { get; }

	/// <summary>
	/// Gets how many times the feeds published (once for a burst of document events, phase 10 part A review 9), how many entries they handed to the tracker, and the time that took; the tests
	/// and the performance pass read them.
	/// </summary>
	internal (int Publishes, long Entries, TimeSpan Time) PublishStatistics => (Volatile.Read(ref _publishes), Interlocked.Read(ref _publishedEntries), TimeSpan.FromTicks(Interlocked.Read(ref _publishTicks)));

	/// <summary>
	/// Replaces the problems of a source, such as a build or the project problems of a language.
	/// </summary>
	/// <param name="source">The name of the source; it is the source column of the list.</param>
	/// <param name="problems">The problems; an empty list removes the source.</param>
	public void SetProblems(string source, IReadOnlyList<ScriptProblem> problems)
	{
		// One build names a file many times; each spelling is mapped once, and the final path of the script folder is read once for all of them.
		Dictionary<string, string> spellings = new(StringComparer.OrdinalIgnoreCase);
		ScriptFolderResolver resolver = new(_workspace.ScriptFolder);

		Tracker.SetSourceProblems(source, [.. problems.Select(problem => ToEntry(problem, spellings, resolver))]);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		Tracker.Changed -= HandleTrackerChanged;
		_documents.OpenEditorsChanged -= HandleOpenEditorsChanged;

		foreach (ActiveBinding binding in _bindings.Bindings)
		{
			binding.FeaturesCreated -= HandleFeaturesCreated;
			binding.FeaturesDisposing -= HandleFeaturesDisposing;
		}

		foreach (BindingFeed feed in _feeds.Values)
			feed.Dispose();

		_feeds.Clear();
	}

	/// <summary>
	/// Lists every problem once: the build repeats what the analysis already reported for the same place, so the copies that agree in file, place, severity and text count as one.
	/// The Problems list, the badges of the Explorer, the agent and the counts of the status bar all read this list, so they never disagree.
	/// </summary>
	/// <returns>The problems of the tracker without the repeats, in the order of the tracker.</returns>
	public IReadOnlyList<ProblemEntry> GetDistinctEntries()
		=> [.. Tracker.Entries.DistinctBy(static entry => (entry.DocumentUri, entry.Range, entry.Severity, entry.Message))];

	/// <summary>
	/// Lists the problems of one document, each once (see <see cref="GetDistinctEntries()"/>).
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <returns>The problems of the document, ordered by severity, line and character.</returns>
	public IReadOnlyList<ProblemEntry> GetDistinctEntries(DocumentUri documentUri)
		=> [.. Tracker.GetEntries(documentUri).DistinctBy(static entry => (entry.Range, entry.Severity, entry.Message))];

	private void HandleTrackerChanged(object? sender, EventArgs e)
	{
		// The tracker raises once for a publish of several documents, and the count reads the list that the other views read.
		IReadOnlyList<ProblemEntry> entries = GetDistinctEntries();

		_counts.Set(entries.Count(static entry => entry.Severity == DiagnosticSeverity.Error), entries.Count(static entry => entry.Severity == DiagnosticSeverity.Warning));
	}

	// A file was opened in an editor or is closing: the tab list is final only after the work in progress, so the library files are listed again then.
	private void HandleOpenEditorsChanged(object? sender, EventArgs e)
		=> _dispatcher.Post(() =>
		{
			if (_isDisposed)
				return;

			foreach (BindingFeed feed in _feeds.Values)
				feed.RefreshLibraryFiles();
		});

	private void HandleFeaturesCreated(object? sender, EventArgs e)
	{
		if (sender is ActiveBinding binding)
			Attach(binding);
	}

	// The feature set of a binding is going away (a restart of its server): its feed ends with it, so the old provider is no longer listened to, a late event of it
	// changes nothing, and the new set starts a feed of its own.
	private void HandleFeaturesDisposing(object? sender, EventArgs e)
	{
		if (sender is not ActiveBinding binding)
			return;

		if (_feeds.Remove(binding, out BindingFeed? feed))
			feed.Dispose();
	}

	private void Attach(ActiveBinding binding)
	{
		if (_feeds.Remove(binding, out BindingFeed? old))
			old.Dispose();

		TombLib.Scripting.Languages.LanguageFeatures features = binding.GetFeatures().Features;

		if (features.DiagnosticsSource is null && features.WorkspaceDiagnostics is null)
			return;

		_feeds[binding] = new BindingFeed(this, binding, SourceOf(binding));
	}

	// Each binding has its own list in the tracker: two bindings of one language (two Lua roots) would otherwise replace each other's problems. The name is the
	// display name of the language, and with more than one binding of the language it carries the key of the binding too.
	private string SourceOf(ActiveBinding binding)
		=> _bindings.GetBindings(binding.Language.Id).Count > 1 ? binding.Language.DisplayName + " (" + binding.Key + ")" : binding.Language.DisplayName;

	private ProblemEntry ToEntry(ScriptProblem problem, Dictionary<string, string> spellings, ScriptFolderResolver resolver)
	{
		// A problem that belongs to no file is shown against the script folder, so the list can still group it. A file of the script folder is named by the spelling of the workspace, the
		// one of its tab, so the problem is found by the buffer, the squiggles and the agent.
		string path = Path.GetFullPath(problem.FilePath ?? _workspace.ScriptFolder);

		if (problem.FilePath is not null)
		{
			if (!spellings.TryGetValue(path, out string? mapped))
				spellings[path] = mapped = resolver.InWorkspaceSpelling(path);

			path = mapped;
		}

		DocumentUri uri = DocumentUri.FromLocalPath(path);
		TextPositionRange range = problem.Range ?? new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0));

		return new ProblemEntry(uri, problem.Severity, problem.Message, range) { Source = problem.Source, Code = problem.Code };
	}

	/// <summary>
	/// Keeps the problems of one source of one binding: the per-document diagnostics of the source and its workspace diagnostics.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A document event stores the problems of that document and marks it changed; one publish for the burst runs at background priority and hands the tracker the changed documents only
	/// (phase 10 part A review 9: a first analysis of a project of 26,000 lines reported its documents one event each, and every event rebuilt the whole list: 41 rebuilds of 4,000
	/// problems, 122,000 entries, in the stall of the window).
	/// </para>
	/// </remarks>
	private sealed class BindingFeed : IDisposable
	{
		private readonly ProblemsService _owner;
		private readonly ActiveBinding _binding;
		private readonly string _source;
		private readonly IDiagnosticsSource? _diagnostics;
		private readonly IWorkspaceDiagnosticsSource? _workspace;
		private readonly Dictionary<DocumentUri, IReadOnlyList<ProblemEntry>> _byDocument;
		private readonly HashSet<DocumentUri> _changed;

		private bool _isDisposed;
		private bool _isPublishQueued;

		public BindingFeed(ProblemsService owner, ActiveBinding binding, string source)
		{
			_owner = owner;
			_binding = binding;
			_source = source;
			_byDocument = new Dictionary<DocumentUri, IReadOnlyList<ProblemEntry>>(owner._identityPolicy.Comparer);
			_changed = new HashSet<DocumentUri>(owner._identityPolicy.Comparer);

			TombLib.Scripting.Languages.LanguageFeatures features = binding.GetFeatures().Features;

			_diagnostics = features.DiagnosticsSource;
			_workspace = features.WorkspaceDiagnostics;

			if (_diagnostics is not null)
				_diagnostics.DiagnosticsChanged += HandleDiagnostics;

			if (_workspace is not null)
			{
				_workspace.WorkspaceDiagnosticsChanged += HandleWorkspaceDiagnostics;

				foreach ((DocumentUri uri, IReadOnlyList<WorkspaceDiagnostic> list) in _workspace.GetWorkspaceDiagnostics())
				{
					_byDocument[uri] = [.. list.Select(diagnostic => ToEntry(uri, diagnostic, _source))];
					_ = _changed.Add(uri);
				}

				Publish();
			}
		}

		/// <summary>
		/// Lists the problems again after a file was opened in or closed from an editor, when a library file of the binding has problems.
		/// </summary>
		public void RefreshLibraryFiles()
		{
			if (_isDisposed)
				return;

			Func<string, bool>? isHidden = CreateHiddenFilter();

			if (isHidden is null)
				return;

			bool any = false;

			foreach (DocumentUri uri in _byDocument.Keys.Where(uri => uri.LocalPath is { } path && isHidden(path)))
				any |= _changed.Add(uri);

			if (any)
				Publish();
		}

		public void Dispose()
		{
			_isDisposed = true;

			if (_diagnostics is not null)
				_diagnostics.DiagnosticsChanged -= HandleDiagnostics;

			if (_workspace is not null)
				_workspace.WorkspaceDiagnosticsChanged -= HandleWorkspaceDiagnostics;

			// What the feed listed goes with it.
			foreach (DocumentUri uri in _byDocument.Keys)
				_ = _owner.Tracker.RemoveDocumentProblems(uri);

			_byDocument.Clear();
			_changed.Clear();
		}

		private void HandleDiagnostics(object? sender, DiagnosticsChangedEventArgs e)
			=> OnUiThread(() =>
			{
				string? text = _owner._documents.TryGetOpenText(e.DocumentUri);

				// One line index serves every diagnostic of the document; the scan from the start of the text that the static overload does for each is quadratic in a large file.
				TextLineMap? lines = text is null ? null : TextLineMap.Build(text);

				_byDocument[e.DocumentUri] = [.. e.Diagnostics.Select(diagnostic => ToEntry(e.DocumentUri, diagnostic, lines))];
				MarkChanged(e.DocumentUri);
			});

		private void HandleWorkspaceDiagnostics(object? sender, WorkspaceDiagnosticsChangedEventArgs e)
			=> OnUiThread(() =>
			{
				// An open document is reported by the per-document path; the workspace list covers the files that are closed.
				if (_owner._documents.TryGetOpenText(e.DocumentUri) is not null)
					return;

				_byDocument[e.DocumentUri] = [.. e.Diagnostics.Select(diagnostic => ToEntry(e.DocumentUri, diagnostic, _source))];
				MarkChanged(e.DocumentUri);
			});

		// A language server reports from a thread of its own, and the tracker, the counts and the editors belong to the UI thread: the work is posted there, and dropped when the feed ended meanwhile.
		private void OnUiThread(Action work)
		{
			if (_owner._dispatcher.CheckAccess())
			{
				if (!_isDisposed)
					work();

				return;
			}

			_owner._dispatcher.Post(() =>
			{
				if (!_isDisposed)
					work();
			});
		}

		// One publish for a burst of events, after the input of the user.
		private void MarkChanged(DocumentUri uri)
		{
			_ = _changed.Add(uri);

			if (_isPublishQueued)
				return;

			_isPublishQueued = true;

			_owner._dispatcher.Post(() =>
			{
				_isPublishQueued = false;

				if (!_isDisposed)
					Publish();
			}, UiDispatcherPriority.Background);
		}

		// The problems of a library file stay in the dictionary, so opening the file shows them without a new analysis, and only an open file lists them. Only the documents that changed
		// since the last publish are handed to the tracker.
		private void Publish()
		{
			if (_changed.Count == 0)
				return;

			Func<string, bool>? isHidden = CreateHiddenFilter();
			long started = Stopwatch.GetTimestamp();
			long entries = 0;

			// One call for the whole burst: the tracker raises Changed once, so the views and the counts read the list once.
			Dictionary<DocumentUri, IReadOnlyList<ProblemEntry>> batch = new(_owner._identityPolicy.Comparer);

			foreach (DocumentUri uri in _changed)
			{
				IReadOnlyList<ProblemEntry> problems = IsHiddenFile(uri, isHidden) ? [] : _byDocument.GetValueOrDefault(uri) ?? [];

				entries += problems.Count;
				batch[uri] = problems;
			}

			_owner.Tracker.SetDocumentProblems(batch);
			_changed.Clear();

			_ = Interlocked.Increment(ref _owner._publishes);
			_ = Interlocked.Add(ref _owner._publishedEntries, entries);
			_ = Interlocked.Add(ref _owner._publishTicks, Stopwatch.GetElapsedTime(started).Ticks);
		}

		private bool IsHiddenFile(DocumentUri uri, Func<string, bool>? isHidden)
			=> isHidden is not null && uri.LocalPath is { } path && isHidden(path) && !_owner._documents.IsOpenInEditor(uri);

		// A file that the workspace list leaves out until it is opened: a library file of the language, and a file of a folder that the profile leaves out in full. The answer for a folder
		// is kept for the length of one pass, because a publish asks it for every file of the project.
		private Func<string, bool>? CreateHiddenFilter()
		{
			Func<string, bool>? isLibrary = _binding.Module.GetLibraryFilter(_binding);
			ScriptEngineProfileMatcher matcher = _owner._bindings.Matcher;
			Dictionary<string, bool> folders = new(StringComparer.OrdinalIgnoreCase);

			return path =>
			{
				if (isLibrary is not null && isLibrary(path))
					return true;

				if (Path.GetDirectoryName(path) is not { } folder)
					return false;

				if (!folders.TryGetValue(folder, out bool isLeftOut))
					folders[folder] = isLeftOut = matcher.IsFolderExcluded(folder);

				return isLeftOut;
			};
		}

		private ProblemEntry ToEntry(DocumentUri uri, Diagnostic diagnostic, TextLineMap? lines)
		{
			TextPositionRange range = lines is not null && diagnostic.Range.FitsWithin(lines.TextLength)
				? lines.GetPositionRange(diagnostic.Range)
				: new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0));

			return new ProblemEntry(uri, diagnostic.Severity, diagnostic.Message, range) { Code = diagnostic.Code, Source = _source };
		}

		private static ProblemEntry ToEntry(DocumentUri uri, WorkspaceDiagnostic diagnostic, string source)
			=> new(uri, diagnostic.Severity, diagnostic.Message, diagnostic.Range) { Code = diagnostic.Code, Source = source };
	}
}
