using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Navigation;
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
internal sealed record ProblemRow(ProblemEntry Entry, string Severity, string File, int Row)
{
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
/// The view model of the Problems list (plan T20): the rows of the tracker, the summary, and the navigation to a problem.
/// </summary>
/// <remarks>
/// A change of the tracker refreshes the list once for a burst of changes. Opening a row (Enter, double-click) goes to its place through the navigation
/// service, which records the jump in the navigation history.
/// </remarks>
internal sealed partial class ProblemsViewModel : ObservableObject, IDisposable
{
	private readonly ProblemsService _service;
	private readonly INavigationService _navigation;
	private readonly ILocalizationService _localization;
	private readonly IUiDispatcher _dispatcher;
	private readonly string _scriptFolder;

	private bool _refreshPending;
	private bool _isDisposed;

	[ObservableProperty]
	private string _summary = string.Empty;

	[ObservableProperty]
	private ProblemRow? _selectedRow;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProblemsViewModel"/> class.
	/// </summary>
	/// <param name="service">The problems of the project.</param>
	/// <param name="navigation">The navigation service.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="workspace">The workspace, whose script folder the file column is relative to.</param>
	public ProblemsViewModel(ProblemsService service, INavigationService navigation, ILocalizationService localization, IUiDispatcher dispatcher, ScriptWorkspace workspace)
	{
		_service = service;
		_navigation = navigation;
		_localization = localization;
		_dispatcher = dispatcher;
		_scriptFolder = workspace.ScriptFolder;

		service.Tracker.Changed += HandleChanged;
		Refresh();
	}

	/// <summary>
	/// Gets the rows of the list.
	/// </summary>
	public ObservableCollection<ProblemRow> Rows { get; } = [];

	/// <summary>
	/// Gets a value indicating whether the list is empty, for the empty state.
	/// </summary>
	public bool IsEmpty => Rows.Count == 0;

	/// <summary>
	/// Gets the text of the empty state.
	/// </summary>
	public string EmptyText => _localization["~TombIDE.Problems.Empty"];

	/// <summary>
	/// Rebuilds the rows from the tracker.
	/// </summary>
	public void Refresh()
	{
		_refreshPending = false;

		// The build repeats what the analysis already reported for the same place: one row for the same file, place, severity and text.
		ProblemRow[] rows = [.. Flatten(_service.Tracker.Groups).DistinctBy(static entry => (entry.DocumentUri, entry.Range, entry.Severity, entry.Message)).Select(ToRow).OrderBy(static row => row.Entry.Severity).ThenBy(static row => row.File, StringComparer.OrdinalIgnoreCase).ThenBy(static row => row.Row)];

		Rows.Clear();

		foreach (ProblemRow row in rows)
			Rows.Add(row);

		Summary = _localization.Format(
			"~TombIDE.Problems.Summary",
			rows.Count(static row => row.Entry.Severity == DiagnosticSeverity.Error),
			rows.Count(static row => row.Entry.Severity == DiagnosticSeverity.Warning),
			rows.Count(static row => row.Entry.Severity is not (DiagnosticSeverity.Error or DiagnosticSeverity.Warning)));
		OnPropertyChanged(nameof(IsEmpty));
	}

	/// <summary>
	/// Goes to the place of a problem.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <returns>A task that completes when the place is shown.</returns>
	[RelayCommand]
	private async Task OpenAsync(ProblemRow? row)
	{
		if (row is null || row.Entry.DocumentUri.LocalPath is not { } path || !File.Exists(path))
			return;

		_ = await _navigation.GoToAsync(new NavigationTarget(row.Entry.DocumentUri, row.Row > 0 ? row.Entry.Range : null)).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_service.Tracker.Changed -= HandleChanged;
	}

	private static IEnumerable<ProblemEntry> Flatten(IReadOnlyList<ProblemGroup> groups)
	{
		foreach (ProblemGroup group in groups)
		{
			foreach (ProblemEntry entry in group.Entries)
				yield return entry;

			foreach (ProblemEntry entry in Flatten(group.Children))
				yield return entry;
		}
	}

	private ProblemRow ToRow(ProblemEntry entry)
	{
		string path = entry.DocumentUri.LocalPath ?? entry.DocumentUri.ToString();
		string relative = Path.GetRelativePath(_scriptFolder, path);

		if (relative.StartsWith("..", StringComparison.Ordinal))
			relative = path;

		bool hasLine = entry.Range.Start.Line > 0 || entry.Range.Start.Character > 0 || entry.Range.End.Line > 0 || entry.Range.End.Character > 0;

		return new ProblemRow(entry, SeverityText(entry.Severity), relative == "." ? Path.GetFileName(_scriptFolder) : relative, hasLine ? entry.Range.Start.Line + 1 : 0);
	}

	private string SeverityText(DiagnosticSeverity severity)
		=> _localization["~TombIDE.Problems.Severity." + severity];

	private void HandleChanged(object? sender, EventArgs e)
	{
		if (_refreshPending)
			return;

		_refreshPending = true;

		// One refresh for a burst of changes, on the UI thread.
		_dispatcher.Post(Refresh);
	}
}
