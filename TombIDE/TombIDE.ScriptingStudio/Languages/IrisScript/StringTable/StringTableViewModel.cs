using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Scripting.IrisScript.StringTables;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

/// <summary>
/// The string table as the grid shows it (plan phase 6, string table editor): the sections and rows of the text of the document, and the commands that
/// change a row.
/// </summary>
/// <remarks>
/// <para>
/// The text of the document is the one source of truth. A change of a row is a minimal text edit (<see cref="IrisScriptStringTableText"/>) that the
/// document view publishes on the spot; a change of the document behind the table (the code view, a reload, an undo) parses the text again and updates
/// the rows in place. A text that is no string table leaves the table read-only with the reason, and the file is never rewritten from it. Undo is
/// the history of the document, so the table keeps no stack of its own.
/// </para>
/// </remarks>
internal sealed partial class StringTableViewModel : ObservableObject, IDisposable
{
	/// <summary>
	/// The smallest zoom, a quarter of the size.
	/// </summary>
	public const double MinZoom = 0.25;

	/// <summary>
	/// The largest zoom, four times the size.
	/// </summary>
	public const double MaxZoom = 4.0;

	private const double ZoomStep = 0.15;

	private readonly StringTableDocumentView _document;
	private readonly StringTableHistory _history;
	private readonly ILocalizationService _localization;
	private readonly Func<Task> _viewCode;
	private readonly IStringTableDiagnostics? _diagnostics;
	private readonly EditorSettingsService? _editor;
	private readonly Action<Action>? _post;

	private IrisScriptStringTableText _table;
	private bool _isDisposed;

	[ObservableProperty]
	private StringTableSectionViewModel? _selectedSection;

	[ObservableProperty]
	private bool _isReadOnly;

	[ObservableProperty]
	private string _message = string.Empty;

	[ObservableProperty]
	private double _zoom = 1.0;

	[ObservableProperty]
	private string _filterText = string.Empty;

	[ObservableProperty]
	private FontFamily _fontFamily = new("Consolas");

	[ObservableProperty]
	private double _fontSize = 16.0;

	/// <summary>
	/// Initializes a new instance of the <see cref="StringTableViewModel"/> class.
	/// </summary>
	/// <param name="document">The view of the document; it holds the text.</param>
	/// <param name="history">Records the changes of the table in the history of the document.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="viewCode">Opens the text editor of the same document.</param>
	public StringTableViewModel(
		StringTableDocumentView document,
		StringTableHistory history,
		ILocalizationService localization,
		Func<Task> viewCode,
		IStringTableDiagnostics? diagnostics = null,
		EditorSettingsService? editor = null,
		Action<Action>? post = null)
	{
		_document = document;
		_history = history;
		_localization = localization;
		_viewCode = viewCode;
		_diagnostics = diagnostics;
		_editor = editor;
		_post = post;

		_table = IrisScriptStringTableText.Parse(document.Text);

		document.TextReplaced += HandleTextReplaced;
		document.LeaseChanged += HandleLeaseChanged;

		if (diagnostics is not null)
			diagnostics.Changed += HandleDiagnosticsChanged;

		if (editor is not null)
		{
			editor.Changed += HandleEditorChanged;
			ReadEditorFont();
		}

		Sync();
	}

	/// <summary>
	/// Gets the sections, one tab each.
	/// </summary>
	public ObservableCollection<StringTableSectionViewModel> Sections { get; } = [];

	/// <summary>
	/// Gets a value indicating whether a message is shown: the text is no string table.
	/// </summary>
	public bool HasMessage => Message.Length > 0;

	/// <summary>
	/// Gets the text that follows the file name in the tab of the table, which tells it from the code tab of the same file.
	/// </summary>
	public string TabSuffix => _localization["~TombIDE.StringTable.TabSuffix"];

	/// <summary>
	/// Gets the zoom as a percentage, for the status text.
	/// </summary>
	public int ZoomPercent => (int)Math.Round(Zoom * 100.0);

	/// <summary>
	/// Gives a row another string, as the commit of a cell does.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="value">The text of the cell.</param>
	public void CommitValue(StringTableRowViewModel row, string value)
	{
		int sectionIndex = Sections.IndexOf(row.Section);
		int rowIndex = row.Section.Rows.IndexOf(row);

		if (IsReadOnly || sectionIndex < 0 || rowIndex < 0)
		{
			row.Refresh();

			return;
		}

		Apply(_table.SetValue(sectionIndex, rowIndex, value ?? string.Empty), _localization.Format("~TombIDE.StringTable.EditDescription", row.Hex));

		// A text that normalizes to what the row holds (an empty cell on a NULL row) changes nothing, but the cell still shows what the user typed.
		row.Refresh();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_document.TextReplaced -= HandleTextReplaced;
		_document.LeaseChanged -= HandleLeaseChanged;

		if (_diagnostics is not null)
			_diagnostics.Changed -= HandleDiagnosticsChanged;

		(_diagnostics as IDisposable)?.Dispose();

		if (_editor is not null)
			_editor.Changed -= HandleEditorChanged;
	}

	[RelayCommand(CanExecute = nameof(CanAddString))]
	private void AddString()
	{
		// A direct call of the command does not check CanExecute, so a read-only table is guarded here too (the text must not be written).
		if (!CanAddString() || SelectedSection is not { } section)
			return;

		Apply(_table.AddRow(Sections.IndexOf(section)), _localization["~TombIDE.StringTable.AddDescription"]);

		section.SelectedRow = section.Rows.LastOrDefault();
	}

	private bool CanAddString()
		=> !IsReadOnly && SelectedSection is { IsExtraNg: true };

	// No confirmation: the removal is one undo step of the document, which the old "cannot be undone" question was about.
	[RelayCommand(CanExecute = nameof(CanRemoveLastString))]
	private void RemoveLastString()
	{
		if (CanRemoveLastString() && SelectedSection is { } section)
			Apply(_table.RemoveLastRow(Sections.IndexOf(section)), _localization["~TombIDE.StringTable.RemoveDescription"]);
	}

	private bool CanRemoveLastString()
		=> !IsReadOnly && SelectedSection is { IsExtraNg: true, Rows.Count: > 0 };

	[RelayCommand(CanExecute = nameof(CanClearString))]
	private void ClearString()
	{
		if (SelectedSection?.SelectedRow is { } row)
			CommitValue(row, string.Empty);
	}

	private bool CanClearString()
		=> !IsReadOnly && SelectedSection?.SelectedRow is not null;

	/// <summary>
	/// Occurs when a row was shown on request (a diagnostic was followed), so the grid scrolls to it and puts the focus on its string.
	/// </summary>
	public event EventHandler<RowRevealedEventArgs>? RowRevealed;

	/// <summary>
	/// Selects the row of a line of the document, as a jump from the Problems list does.
	/// </summary>
	/// <param name="line">The zero-based line of the text of the document.</param>
	/// <param name="activate">Whether the grid takes the keyboard focus.</param>
	/// <returns><see langword="true"/> when the line holds a row.</returns>
	public bool TryReveal(int line, bool activate = true)
	{
		if (!_table.IsValid || !_table.TryFindRowAtLine(line, out int sectionIndex, out int rowIndex) || sectionIndex >= Sections.Count || rowIndex >= Sections[sectionIndex].Rows.Count)
			return false;

		StringTableSectionViewModel section = Sections[sectionIndex];
		StringTableRowViewModel row = section.Rows[rowIndex];

		// A filter that hides the row would hide the jump, so it goes.
		if (FilterText.Length > 0)
			FilterText = string.Empty;

		SelectedSection = section;
		section.SelectedRow = row;
		RowRevealed?.Invoke(this, new RowRevealedEventArgs(row, activate));

		return true;
	}

	[RelayCommand]
	private void ClearFilter()
		=> FilterText = string.Empty;

	partial void OnFilterTextChanged(string value)
	{
		foreach (StringTableSectionViewModel section in Sections)
			section.RefreshFilter();
	}

	[RelayCommand]
	private void PreviousSection()
		=> SelectSection(-1);

	[RelayCommand]
	private void NextSection()
		=> SelectSection(1);

	[RelayCommand]
	private Task ViewCode()
		=> _viewCode();

	[RelayCommand]
	private void ZoomIn()
		=> Zoom = Math.Min(MaxZoom, Math.Round(Zoom + ZoomStep, 2));

	[RelayCommand]
	private void ZoomOut()
		=> Zoom = Math.Max(MinZoom, Math.Round(Zoom - ZoomStep, 2));

	[RelayCommand]
	private void ResetZoom()
		=> Zoom = 1.0;

	partial void OnZoomChanged(double value)
		=> OnPropertyChanged(nameof(ZoomPercent));

	partial void OnMessageChanged(string value)
		=> OnPropertyChanged(nameof(HasMessage));

	partial void OnIsReadOnlyChanged(bool value)
		=> NotifyEditCommands();

	partial void OnSelectedSectionChanged(StringTableSectionViewModel? oldValue, StringTableSectionViewModel? newValue)
	{
		if (oldValue is not null)
			oldValue.PropertyChanged -= HandleSectionPropertyChanged;

		if (newValue is not null)
			newValue.PropertyChanged += HandleSectionPropertyChanged;

		NotifyEditCommands();
	}

	private void NotifyEditCommands()
	{
		AddStringCommand.NotifyCanExecuteChanged();
		RemoveLastStringCommand.NotifyCanExecuteChanged();
		ClearStringCommand.NotifyCanExecuteChanged();
	}

	private void HandleSectionPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(StringTableSectionViewModel.SelectedRow))
			ClearStringCommand.NotifyCanExecuteChanged();
	}

	private void SelectSection(int step)
	{
		int index = SelectedSection is null ? 0 : Sections.IndexOf(SelectedSection) + step;

		if (index >= 0 && index < Sections.Count)
			SelectedSection = Sections[index];
	}

	// The edit becomes the text of the document: recorded in its history, then published by the view.
	private void Apply(IrisScriptStringTableEdit edit, string description)
	{
		string before = _document.Text;
		string after = _table.Apply(edit);

		if (string.Equals(before, after, StringComparison.Ordinal))
			return;

		_history.Record(before, after, description);
		_document.Edit(after);

		_table = IrisScriptStringTableText.Parse(after);
		Sync();
	}

	private void HandleTextReplaced(object? sender, StringTableTextReplacedEventArgs e)
	{
		_history.Record(e.Before, e.After, _localization["~TombIDE.StringTable.ChangeDescription"]);

		_table = IrisScriptStringTableText.Parse(e.After);
		Sync();

		// An undo or a redo shows the string that it changed, as the editor of WinForms did (parity recheck P16); the focus stays where it is.
		if (_history.IsUndoRunning && FindFirstChangedLine(e.Before, e.After) is { } line)
			RevealNear(line);
	}

	// The row of the line, or the row before it when the line holds none (the text ends with a newline, a comment or a section header follows): the place that the undo changed.
	private void RevealNear(int line)
	{
		for (int candidate = line; candidate >= 0; candidate--)
		{
			if (TryReveal(candidate, activate: false))
				return;
		}
	}

	// The zero-based line of the second text where it starts to differ from the first one, or null when the lines are the same.
	private static int? FindFirstChangedLine(string before, string after)
	{
		string[] oldLines = before.Split('\n');
		string[] newLines = after.Split('\n');

		for (int i = 0; i < newLines.Length; i++)
		{
			if (i >= oldLines.Length || !string.Equals(oldLines[i], newLines[i], StringComparison.Ordinal))
				return i;
		}

		// Lines that were removed from the end: the table shows the last row that is left.
		return newLines.Length < oldLines.Length ? newLines.Length - 1 : null;
	}

	private void HandleLeaseChanged(object? sender, EventArgs e)
		=> UpdateReadOnly();

	// Shows the parsed table: the sections of the same names are updated in place, and a table of other sections is built again around the selected one.
	private void Sync()
	{
		if (_table.IsValid)
		{
			Message = string.Empty;

			if (Sections.Select(static section => section.Name).SequenceEqual(_table.Sections.Select(static section => section.Name), StringComparer.Ordinal))
			{
				for (int i = 0; i < Sections.Count; i++)
					Sections[i].Update(_table.Sections[i]);
			}
			else
			{
				string? selected = SelectedSection?.Name;

				Sections.Clear();

				foreach (IrisScriptStringTableTextSection section in _table.Sections)
					Sections.Add(new StringTableSectionViewModel(this, section));

				SelectedSection = Sections.FirstOrDefault(section => section.Name == selected) ?? Sections.FirstOrDefault();
			}
		}
		else
		{
			// The grid keeps the rows it showed, read-only, and says why; nothing writes the file.
			IrisScriptStringTableDiagnostic first = _table.Diagnostics[0];

			Message = _localization.Format("~TombIDE.StringTable.NotATable", first.Line, first.Message);
		}

		ApplyDiagnostics();
		UpdateReadOnly();
	}

	private void ApplyDiagnostics()
	{
		IReadOnlyList<StringTableDiagnostic> diagnostics = _diagnostics?.Read() ?? [];
		var byRow = new Dictionary<StringTableRowViewModel, List<StringTableDiagnostic>>();

		if (_table.IsValid)
		{
			foreach (StringTableDiagnostic diagnostic in diagnostics)
			{
				if (_table.TryFindRowAtLine(diagnostic.Line, out int sectionIndex, out int rowIndex) && sectionIndex < Sections.Count && rowIndex < Sections[sectionIndex].Rows.Count)
				{
					StringTableRowViewModel row = Sections[sectionIndex].Rows[rowIndex];

					if (!byRow.TryGetValue(row, out List<StringTableDiagnostic>? list))
						byRow[row] = list = [];

					list.Add(diagnostic);
				}
			}
		}

		foreach (StringTableSectionViewModel section in Sections)
		{
			foreach (StringTableRowViewModel row in section.Rows)
				row.SetDiagnostics(byRow.TryGetValue(row, out List<StringTableDiagnostic>? found) ? found : []);

			section.NotifyDiagnosticsChanged();
		}
	}

	private void HandleDiagnosticsChanged(object? sender, EventArgs e)
	{
		if (_post is null)
			ApplyDiagnostics();
		else
			_post(ApplyDiagnostics);
	}

	private void HandleEditorChanged(object? sender, EventArgs e)
	{
		if (_post is null)
			ReadEditorFont();
		else
			_post(ReadEditorFont);
	}

	// The grid takes the font of the editors, live.
	private void ReadEditorFont()
	{
		if (_editor is null)
			return;

		FontFamily = new FontFamily(_editor.Current.FontFamily);
		FontSize = _editor.Current.FontSize;
	}

	private void UpdateReadOnly()
	{
		IsReadOnly = !_table.IsValid || _document.IsLeased;
		NotifyEditCommands();
	}
}

/// <summary>
/// A row that was shown on request.
/// </summary>
/// <param name="row">The row.</param>
/// <param name="activate">Whether the grid takes the keyboard focus.</param>
internal sealed class RowRevealedEventArgs(StringTableRowViewModel row, bool activate) : EventArgs
{
	/// <summary>
	/// Gets the row.
	/// </summary>
	public StringTableRowViewModel Row { get; } = row;

	/// <summary>
	/// Gets a value indicating whether the grid takes the keyboard focus.
	/// </summary>
	public bool Activate { get; } = activate;
}
