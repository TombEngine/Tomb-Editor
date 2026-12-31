using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Icons;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.State;
using TombLib.Scripting;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// One line of the Problems list.
/// </summary>
/// <param name="Entry">The problem.</param>
/// <param name="Severity">The severity as text, for the column and the sort.</param>
/// <param name="File">The file, relative to the script folder when it lies below it.</param>
/// <param name="Row">The line of the problem, 1-based; <c>0</c> when the problem belongs to no line.</param>
/// <param name="Column">The column of the problem, 1-based; <c>0</c> when the problem belongs to no line.</param>
internal sealed record ProblemRow(ProblemEntry Entry, string Severity, string File, int Row, int Column)
{
	/// <summary>
	/// Gets the name that a screen reader reads for the row: the severity, the message, the file and the place, in the language of the studio.
	/// </summary>
	public string AccessibleName { get; init; } = string.Empty;

	/// <summary>
	/// Returns the name of the row, which is what a reader that takes the text of the item says.
	/// </summary>
	/// <returns>The name.</returns>
	public override string ToString()
		=> AccessibleName.Length > 0 ? AccessibleName : $"{Severity}: {Message}";

	/// <summary>
	/// Gets the icon of the severity.
	/// </summary>
	public StudioIcon Icon => SymbolIcons.For(Entry.Severity);

	/// <summary>
	/// Gets the description of the problem.
	/// </summary>
	public string Message => Entry.Message;

	/// <summary>
	/// Gets the source of the problem: a language, a builder.
	/// </summary>
	public string Source => Entry.Source ?? string.Empty;

	/// <summary>
	/// Gets the code of the problem, or an empty text.
	/// </summary>
	public string Code => Entry.Code ?? string.Empty;
}

/// <summary>
/// One entry of the source selector of the Problems list.
/// </summary>
/// <param name="Value">The source, or an empty text for all sources.</param>
/// <param name="Label">What the selector shows.</param>
internal sealed record ProblemSourceOption(string Value, string Label);

/// <summary>
/// The view model of the Problems list: the rows of the tracker under the filters, the counts, the persisted choices and the navigation to a problem.
/// </summary>
/// <remarks>
/// <para>
/// The list is filtered like the Error List of Visual Studio: a scope (the active document, the open documents, the whole project), Errors, Warnings and Messages toggles
/// that carry the number of problems of their kind in the scope, a source selector and a text search over the description, the source and the file. The counts
/// follow the scope and ignore the toggles, so a switched-off kind still says how many it holds. A change of the tracker, of the tabs or of the active document
/// refreshes the list once for a burst of changes. The choices are kept per project in <c>problems.json</c> (written 400 ms after a change and when the studio
/// stops, restored when the model is created). Opening a row (Enter, a double-click) goes to its place through the navigation service, which records the jump.
/// </para>
/// </remarks>
internal sealed partial class ProblemsViewModel : ObservableObject, IDisposable
{
	private static readonly TimeSpan s_saveDelay = TimeSpan.FromMilliseconds(400);

	private readonly ProblemsService _service;
	private readonly INavigationService _navigation;
	private readonly ILocalizationService _localization;
	private readonly IUiDispatcher _dispatcher;
	private readonly DocumentSession _documents;
	private readonly ProjectStateService _state;
	private readonly ILogger _logger;
	private readonly string _scriptFolder;

	private List<ProblemRow> _all = [];

	// The row that the user chose, also while the filters hide it.
	private ProblemRow? _chosenRow;
	private bool _isFiltering;
	private IDisposable? _saveTimer;
	private bool _refreshPending;
	private bool _filterPending;
	private bool _isRestoring = true;
	private bool _isDisposed;

	[ObservableProperty]
	private IReadOnlyList<ProblemRow> _rows = [];

	[ObservableProperty]
	private ProblemRow? _selectedRow;

	[ObservableProperty]
	private ProblemScope _scope = ProblemScope.EntireProject;

	[ObservableProperty]
	private bool _showErrors = true;

	[ObservableProperty]
	private bool _showWarnings = true;

	[ObservableProperty]
	private bool _showMessages = true;

	[ObservableProperty]
	private string _sourceFilter = string.Empty;

	[ObservableProperty]
	private string _searchText = string.Empty;

	[ObservableProperty]
	private bool _groupByFile;

	[ObservableProperty]
	private int _errorCount;

	[ObservableProperty]
	private int _warningCount;

	[ObservableProperty]
	private int _messageCount;

	[ObservableProperty]
	private IReadOnlyList<ProblemSourceOption> _sources = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="ProblemsViewModel"/> class.
	/// </summary>
	/// <param name="service">The problems of the project.</param>
	/// <param name="navigation">The navigation service.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="workspace">The workspace, whose script folder the file column is relative to.</param>
	/// <param name="documents">The documents, which the scopes follow.</param>
	/// <param name="state">The state of the project, which keeps the choices.</param>
	/// <param name="logger">The logger.</param>
	public ProblemsViewModel(
		ProblemsService service,
		INavigationService navigation,
		ILocalizationService localization,
		IUiDispatcher dispatcher,
		ScriptWorkspace workspace,
		DocumentSession documents,
		ProjectStateService state,
		ILogger<ProblemsViewModel> logger)
	{
		_service = service;
		_navigation = navigation;
		_localization = localization;
		_dispatcher = dispatcher;
		_documents = documents;
		_state = state;
		_logger = logger;
		_scriptFolder = workspace.ScriptFolder;

		service.Tracker.Changed += HandleChanged;
		documents.Layout.Changed += HandleLayoutChanged;

		Reload();

		_ = RestoreAsync();
	}

	/// <summary>
	/// Occurs when the list should be shown (the status bar asked for the errors or the warnings).
	/// </summary>
	public event EventHandler? ShowRequested;

	/// <summary>
	/// Gets a value indicating whether the list is empty, for the empty state.
	/// </summary>
	public bool IsEmpty => Rows.Count == 0;

	/// <summary>
	/// Gets the text of the empty state.
	/// </summary>
	public string EmptyText => _localization[_all.Count == 0 ? "~TombIDE.Problems.Empty" : "~TombIDE.Problems.NoneShown"];

	/// <summary>
	/// Gets the text of the Errors toggle.
	/// </summary>
	public string ErrorsText => _localization.Format("~TombIDE.Problems.ErrorsToggle", ErrorCount);

	/// <summary>
	/// Gets the text of the Warnings toggle.
	/// </summary>
	public string WarningsText => _localization.Format("~TombIDE.Problems.WarningsToggle", WarningCount);

	/// <summary>
	/// Gets the text of the Messages toggle.
	/// </summary>
	public string MessagesText => _localization.Format("~TombIDE.Problems.MessagesToggle", MessageCount);

	/// <summary>
	/// Gets the scopes the selector offers, with their texts.
	/// </summary>
	public IReadOnlyList<KeyValuePair<ProblemScope, string>> Scopes =>
	[
		new(ProblemScope.CurrentDocument, _localization["~TombIDE.Problems.Scope.CurrentDocument"]),
		new(ProblemScope.OpenDocuments, _localization["~TombIDE.Problems.Scope.OpenDocuments"]),
		new(ProblemScope.EntireProject, _localization["~TombIDE.Problems.Scope.EntireProject"])
	];

	/// <summary>
	/// Rebuilds the rows from the tracker and applies the filters.
	/// </summary>
	public void Reload()
	{
		_refreshPending = false;

		// The build repeats what the analysis already reported for the same place: one row for the same file, place, severity and text.
		_all =
		[
			.. _service.GetDistinctEntries()
				.Select(ToRow)
				.OrderBy(static row => row.Entry.Severity)
				.ThenBy(static row => row.File, StringComparer.OrdinalIgnoreCase)
				.ThenBy(static row => row.Row)
		];

		ApplyFilters();
	}

	/// <summary>
	/// Shows only the problems of one kind of the whole project, as a click on a count of the status bar asks.
	/// </summary>
	/// <param name="severity">The kind: <see cref="DiagnosticSeverity.Error"/> or <see cref="DiagnosticSeverity.Warning"/>.</param>
	public void ShowOnly(DiagnosticSeverity severity)
	{
		Scope = ProblemScope.EntireProject;
		SourceFilter = string.Empty;
		SearchText = string.Empty;
		ShowErrors = severity == DiagnosticSeverity.Error;
		ShowWarnings = severity == DiagnosticSeverity.Warning;
		ShowMessages = severity is not (DiagnosticSeverity.Error or DiagnosticSeverity.Warning);

		ShowRequested?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Writes the choices now (the studio stops, or a test waits for the file).
	/// </summary>
	/// <returns>A task that completes when the file was written.</returns>
	public Task SaveStateAsync()
	{
		_saveTimer?.Dispose();
		_saveTimer = null;

		return _isRestoring ? Task.CompletedTask : _state.WriteAsync(ProblemsState.FileName, new ProblemsState(ProblemsState.CurrentVersion, Scope, ShowErrors, ShowWarnings, ShowMessages, SourceFilter, SearchText, GroupByFile));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_service.Tracker.Changed -= HandleChanged;
		_documents.Layout.Changed -= HandleLayoutChanged;

		_saveTimer?.Dispose();
	}

	/// <summary>
	/// Goes to the place of a problem.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <returns>A task that completes when the place is shown.</returns>
	/// <remarks>A row that is opened while the file of another one still loads is not dropped: the documents open one after the other, so the last row is the one that is shown.</remarks>
	[RelayCommand(AllowConcurrentExecutions = true)]
	private async Task OpenAsync(ProblemRow? row)
	{
		if (row is null || row.Entry.DocumentUri.LocalPath is not { } path || !File.Exists(path))
			return;

		_ = await _navigation.GoToAsync(new NavigationTarget(row.Entry.DocumentUri, row.Row > 0 ? row.Entry.Range : null)).ConfigureAwait(true);
	}

	partial void OnScopeChanged(ProblemScope value)
		=> FilterChanged();

	partial void OnShowErrorsChanged(bool value)
		=> FilterChanged();

	partial void OnShowWarningsChanged(bool value)
		=> FilterChanged();

	partial void OnShowMessagesChanged(bool value)
		=> FilterChanged();

	partial void OnSourceFilterChanged(string value)
		=> FilterChanged();

	partial void OnSearchTextChanged(string value)
		=> FilterChanged();

	partial void OnSelectedRowChanged(ProblemRow? value)
	{
		if (!_isFiltering)
			_chosenRow = value;
	}

	partial void OnGroupByFileChanged(bool value)
		=> ScheduleSave();

	partial void OnErrorCountChanged(int value)
		=> OnPropertyChanged(nameof(ErrorsText));

	partial void OnWarningCountChanged(int value)
		=> OnPropertyChanged(nameof(WarningsText));

	partial void OnMessageCountChanged(int value)
		=> OnPropertyChanged(nameof(MessagesText));

	private static bool IsMessage(DiagnosticSeverity severity)
		=> severity is not (DiagnosticSeverity.Error or DiagnosticSeverity.Warning);

	private void FilterChanged()
	{
		ApplyFilters();
		ScheduleSave();
	}

	// The scope picks the documents; the counts are of the scope, the rows of the scope under the toggles, the source and the text.
	private void ApplyFilters()
	{
		HashSet<DocumentUri>? documents = ScopeDocuments();
		List<ProblemRow> inScope = documents is null ? _all : [.. _all.Where(row => documents.Contains(row.Entry.DocumentUri))];

		ErrorCount = inScope.Count(static row => row.Entry.Severity == DiagnosticSeverity.Error);
		WarningCount = inScope.Count(static row => row.Entry.Severity == DiagnosticSeverity.Warning);
		MessageCount = inScope.Count(static row => IsMessage(row.Entry.Severity));

		Sources =
		[
			new ProblemSourceOption(string.Empty, _localization["~TombIDE.Problems.AllSources"]),
			.. _all.Select(static row => row.Source).Where(static source => source.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).Select(static source => new ProblemSourceOption(source, source))
		];

		// A saved filter whose source is gone (a renamed source, another builder) would hide every problem and say nothing, so a source that no list has filters nothing.
		string sourceFilter = Sources.Any(option => string.Equals(option.Value, SourceFilter, StringComparison.OrdinalIgnoreCase)) ? SourceFilter : string.Empty;
		string text = SearchText.Trim();

		// The grid drops its selection when it gets a new list without the row.
		_isFiltering = true;

		Rows =
		[
			.. inScope.Where(row => (row.Entry.Severity == DiagnosticSeverity.Error ? ShowErrors : row.Entry.Severity == DiagnosticSeverity.Warning ? ShowWarnings : ShowMessages)
				&& (sourceFilter.Length == 0 || string.Equals(row.Source, sourceFilter, StringComparison.OrdinalIgnoreCase))
				&& (text.Length == 0 || row.Message.Contains(text, StringComparison.OrdinalIgnoreCase) || row.Code.Contains(text, StringComparison.OrdinalIgnoreCase) || row.Source.Contains(text, StringComparison.OrdinalIgnoreCase) || row.File.Contains(text, StringComparison.OrdinalIgnoreCase)))
		];

		SelectedRow = Rows.FirstOrDefault(row => row == _chosenRow);
		_isFiltering = false;

		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(EmptyText));
	}

	// The documents of the scope, or null for the whole project.
	private HashSet<DocumentUri>? ScopeDocuments()
	{
		switch (Scope)
		{
			case ProblemScope.CurrentDocument:
				return _documents.Layout.ActiveTab is { } active ? new HashSet<DocumentUri>(_documents.IdentityPolicy.Comparer) { active.DocumentUri } : new HashSet<DocumentUri>(_documents.IdentityPolicy.Comparer);

			case ProblemScope.OpenDocuments:
				return new HashSet<DocumentUri>(_documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(static tab => tab.DocumentUri), _documents.IdentityPolicy.Comparer);

			default:
				return null;
		}
	}

	private ProblemRow ToRow(ProblemEntry entry)
	{
		string path = entry.DocumentUri.LocalPath ?? entry.DocumentUri.ToString();
		string relative = Path.GetRelativePath(_scriptFolder, path);

		if (relative.StartsWith("..", StringComparison.Ordinal))
			relative = path;

		bool hasLine = entry.Range.Start.Line > 0 || entry.Range.Start.Character > 0 || entry.Range.End.Line > 0 || entry.Range.End.Character > 0;

		string severity = SeverityText(entry.Severity);
		string file = relative == "." ? Path.GetFileName(_scriptFolder) : relative;
		int line = hasLine ? entry.Range.Start.Line + 1 : 0;
		int column = hasLine ? entry.Range.Start.Character + 1 : 0;

		return new ProblemRow(entry, severity, file, line, column)
		{
			AccessibleName = hasLine
				? _localization.Format("~TombIDE.Problems.RowName", severity, entry.Message, file, line, column)
				: _localization.Format("~TombIDE.Problems.RowNameNoLine", severity, entry.Message, file)
		};
	}

	private string SeverityText(DiagnosticSeverity severity)
		=> _localization["~TombIDE.Problems.Severity." + severity];

	private void HandleChanged(object? sender, EventArgs e)
		=> Refresh();

	private void HandleLayoutChanged(object? sender, EventArgs e)
	{
		// The tabs and the active document only matter to the two scopes that follow them, and only the filter has to run again, not the read of the tracker.
		if (Scope == ProblemScope.EntireProject || _filterPending)
			return;

		_filterPending = true;

		_dispatcher.Post(() =>
		{
			_filterPending = false;

			ApplyFilters();
		});
	}

	private void Refresh()
	{
		if (_refreshPending)
			return;

		_refreshPending = true;

		// One refresh for a burst of changes, on the UI thread.
		_dispatcher.Post(Reload);
	}

	private void ScheduleSave()
	{
		if (_isRestoring || _isDisposed)
			return;

		_saveTimer?.Dispose();
		_saveTimer = _dispatcher.Schedule(s_saveDelay, () => _ = SaveStateAsync());
	}

	private async Task RestoreAsync()
	{
		try
		{
			ProblemsState? saved = await _state.ReadAsync<ProblemsState>(ProblemsState.FileName).ConfigureAwait(true);

			if (saved is { Version: ProblemsState.CurrentVersion } && Enum.IsDefined(saved.Scope))
			{
				Scope = saved.Scope;
				ShowErrors = saved.ShowErrors;
				ShowWarnings = saved.ShowWarnings;
				ShowMessages = saved.ShowMessages;
				SourceFilter = saved.Source ?? string.Empty;
				SearchText = saved.Text ?? string.Empty;
				GroupByFile = saved.GroupByFile;
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The choices of the Problems list could not be restored.");
		}
		finally
		{
			_isRestoring = false;
		}
	}
}
