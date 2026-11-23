using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Scripting.Building;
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
/// </remarks>
internal sealed class ProblemsService : IDisposable
{
	private readonly ScriptWorkspace _workspace;
	private readonly LanguageBindingRegistry _bindings;
	private readonly DocumentAccess _documents;
	private readonly StudioProblemCounts _counts;
	private readonly DocumentIdentityPolicy _identity;
	private readonly ILogger _logger;
	private readonly IUiDispatcher _dispatcher;
	private readonly Dictionary<ActiveBinding, BindingFeed> _feeds = [];

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProblemsService"/> class and attaches to the bindings of the project.
	/// </summary>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="bindings">The language bindings, whose feature sets feed the tracker as they are created.</param>
	/// <param name="documents">The access to the text of the open documents, which gives a diagnostic its line.</param>
	/// <param name="counts">The counts of the status bar.</param>
	/// <param name="identity">The identity policy of the documents, so the tracker compares files as the store does.</param>
	/// <param name="logger">The logger.</param>
	/// <param name="dispatcher">The UI dispatcher, which the diagnostics that arrive from other threads are posted to.</param>
	public ProblemsService(ScriptWorkspace workspace, LanguageBindingRegistry bindings, DocumentAccess documents, StudioProblemCounts counts, DocumentIdentityPolicy identity, ILogger<ProblemsService> logger, IUiDispatcher dispatcher)
	{
		_dispatcher = dispatcher;
		_workspace = workspace;
		_bindings = bindings;
		_documents = documents;
		_counts = counts;
		_identity = identity;
		_logger = logger;

		Tracker = new ProblemTracker(new ProblemTrackerOptions { Identity = identity });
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
	/// Replaces the problems of a source, such as a build or the project problems of a language.
	/// </summary>
	/// <param name="source">The name of the source; it is the source column of the list.</param>
	/// <param name="problems">The problems; an empty list removes the source.</param>
	public void SetProblems(string source, IReadOnlyList<ScriptProblem> problems)
		=> Tracker.SetSourceProblems(source, [.. problems.Select(ToEntry)]);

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

	private void HandleTrackerChanged(object? sender, EventArgs e)
	{
		Nickelony.CodeKit.Editor.Problems.ProblemCounts counts = Tracker.TotalCounts;

		_counts.Set(counts.Errors, counts.Warnings);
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

		Tracker.SetSourceProblems(SourceOf(binding), []);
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

	private ProblemEntry ToEntry(ScriptProblem problem)
	{
		// A problem that belongs to no file is shown against the script folder, so the list can still group it.
		DocumentUri uri = DocumentUri.FromLocalPath(Path.GetFullPath(problem.FilePath ?? _workspace.ScriptFolder));
		TextPositionRange range = problem.Range ?? new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0));

		return new ProblemEntry(uri, problem.Severity, problem.Message, range) { Source = problem.Source, Code = problem.Code };
	}

	/// <summary>
	/// Keeps the problems of one source of one binding: the per-document diagnostics of the source and its workspace diagnostics.
	/// </summary>
	private sealed class BindingFeed : IDisposable
	{
		private readonly ProblemsService _owner;
		private readonly ActiveBinding _binding;
		private readonly string _source;
		private readonly IDiagnosticsSource? _diagnostics;
		private readonly IWorkspaceDiagnosticsSource? _workspace;
		private readonly Dictionary<DocumentUri, IReadOnlyList<ProblemEntry>> _byDocument;

		private bool _isDisposed;

		public BindingFeed(ProblemsService owner, ActiveBinding binding, string source)
		{
			_owner = owner;
			_binding = binding;
			_source = source;
			_byDocument = new Dictionary<DocumentUri, IReadOnlyList<ProblemEntry>>(owner._identity.Comparer);

			TombLib.Scripting.Languages.LanguageFeatures features = binding.GetFeatures().Features;

			_diagnostics = features.DiagnosticsSource;
			_workspace = features.WorkspaceDiagnostics;

			if (_diagnostics is not null)
				_diagnostics.DiagnosticsUpdated += HandleDiagnostics;

			if (_workspace is not null)
			{
				_workspace.WorkspaceDiagnosticsUpdated += HandleWorkspaceDiagnostics;

				foreach ((DocumentUri uri, IReadOnlyList<WorkspaceDiagnostic> list) in _workspace.GetWorkspaceDiagnostics())
					_byDocument[uri] = [.. list.Select(diagnostic => ToEntry(uri, diagnostic, _source))];

				Publish();
			}
		}

		/// <summary>
		/// Lists the problems again after a file was opened in or closed from an editor, when a library file of the binding has problems.
		/// </summary>
		public void RefreshLibraryFiles()
		{
			if (_isDisposed || _binding.Module.GetLibraryFilter(_binding) is not { } isLibrary)
				return;

			if (_byDocument.Keys.Any(uri => uri.LocalPath is { } path && isLibrary(path)))
				Publish();
		}

		public void Dispose()
		{
			_isDisposed = true;

			if (_diagnostics is not null)
				_diagnostics.DiagnosticsUpdated -= HandleDiagnostics;

			if (_workspace is not null)
				_workspace.WorkspaceDiagnosticsUpdated -= HandleWorkspaceDiagnostics;
		}

		private void HandleDiagnostics(object? sender, DiagnosticsUpdatedEventArgs e)
			=> OnUiThread(() =>
			{
				string? text = _owner._documents.TryGetOpenText(e.DocumentUri);

				_byDocument[e.DocumentUri] = [.. e.Diagnostics.Select(diagnostic => ToEntry(e.DocumentUri, diagnostic, text))];
				Publish();
			});

		private void HandleWorkspaceDiagnostics(object? sender, WorkspaceDiagnosticsUpdatedEventArgs e)
			=> OnUiThread(() =>
			{
				// An open document is reported by the per-document path; the workspace list covers the files that are closed.
				if (_owner._documents.TryGetOpenText(e.DocumentUri) is not null)
					return;

				_byDocument[e.DocumentUri] = [.. e.Diagnostics.Select(diagnostic => ToEntry(e.DocumentUri, diagnostic, _source))];
				Publish();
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

		// The problems of a library file stay in the dictionary, so opening the file shows them without a new analysis, and only an open file lists them.
		private void Publish()
		{
			Func<string, bool>? isLibrary = _binding.Module.GetLibraryFilter(_binding);

			_owner.Tracker.SetSourceProblems(_source, [.. _byDocument.Where(pair => !IsHiddenLibraryFile(pair.Key, isLibrary)).SelectMany(static pair => pair.Value)]);
		}

		private bool IsHiddenLibraryFile(DocumentUri uri, Func<string, bool>? isLibrary)
			=> isLibrary is not null && uri.LocalPath is { } path && isLibrary(path) && !_owner._documents.IsOpenInEditor(uri);

		private ProblemEntry ToEntry(DocumentUri uri, Diagnostic diagnostic, string? text)
		{
			TextPositionRange range = text is not null && diagnostic.Range.FitsWithin(text.Length)
				? TextLineMap.GetPositionRange(text.AsSpan(), diagnostic.Range)
				: new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0));

			return new ProblemEntry(uri, diagnostic.Severity, diagnostic.Message, range) { Code = diagnostic.Code, Source = _source };
		}

		private static ProblemEntry ToEntry(DocumentUri uri, WorkspaceDiagnostic diagnostic, string source)
			=> new(uri, diagnostic.Severity, diagnostic.Message, diagnostic.Range) { Code = diagnostic.Code, Source = source };
	}
}
