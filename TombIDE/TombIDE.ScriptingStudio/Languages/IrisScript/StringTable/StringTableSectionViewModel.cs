using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.CodeKit.Text.Diagnostics;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Data;
using TombIDE.ScriptingStudio.Icons;
using TombLib.Scripting.IrisScript.StringTables;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

/// <summary>
/// One section of the string table, shown as a tab with its grid.
/// </summary>
internal sealed partial class StringTableSectionViewModel : ObservableObject
{
	private readonly StringTableViewModel _owner;

	[ObservableProperty]
	private StringTableRowViewModel? _selectedRow;

	/// <summary>
	/// Initializes a new instance of the <see cref="StringTableSectionViewModel"/> class.
	/// </summary>
	/// <param name="owner">The table the section belongs to.</param>
	/// <param name="section">The section of the parsed table.</param>
	public StringTableSectionViewModel(StringTableViewModel owner, IrisScriptStringTableTextSection section)
	{
		_owner = owner;
		Name = section.Name;
		IsExtraNg = section.IsExtraNg;

		RowsView = CollectionViewSource.GetDefaultView(Rows);
		RowsView.Filter = MatchesFilter;

		foreach (IrisScriptStringTableTextRow row in section.Rows)
			Rows.Add(new StringTableRowViewModel(owner, this, row));
	}

	/// <summary>
	/// Gets the name of the section, which the tab shows.
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// Gets a value indicating whether strings can be added to the section and removed from its end.
	/// </summary>
	public bool IsExtraNg { get; }

	/// <summary>
	/// Gets the rows of the section.
	/// </summary>
	public ObservableCollection<StringTableRowViewModel> Rows { get; } = [];

	/// <summary>
	/// Gets the rows that the filter of the table lets through, which the grid shows.
	/// </summary>
	public ICollectionView RowsView { get; }

	/// <summary>
	/// Gets the number of rows of the section, which the list of sections shows beside the name.
	/// </summary>
	public int RowCount => Rows.Count;

	/// <summary>
	/// Gets the worst severity of the rows of the section, or <see langword="null"/> when no row has a diagnostic.
	/// </summary>
	public DiagnosticSeverity? Severity => SeverityRanking.Worst(Rows.Where(static row => row.Severity is not null).Select(static row => row.Severity!.Value));

	/// <summary>
	/// Gets a value indicating whether a row of the section has a diagnostic.
	/// </summary>
	public bool HasDiagnostic => Severity is not null;

	/// <summary>
	/// Gets the icon of the worst diagnostic of the section.
	/// </summary>
	public StudioIcon Icon => Severity is { } severity ? SymbolIcons.For(severity) : StudioIcon.Text;

	/// <summary>
	/// Applies the filter of the table again.
	/// </summary>
	public void RefreshFilter()
		=> RowsView.Refresh();

	/// <summary>
	/// Tells that the diagnostics of the rows changed.
	/// </summary>
	public void NotifyDiagnosticsChanged()
	{
		OnPropertyChanged(nameof(Severity));
		OnPropertyChanged(nameof(HasDiagnostic));
		OnPropertyChanged(nameof(Icon));
	}

	/// <summary>
	/// Takes the rows of the parsed section: a row that stays is updated in place, so the grid keeps its selection, its scroll position and an edit in progress.
	/// </summary>
	/// <param name="section">The section of the parsed table.</param>
	public void Update(IrisScriptStringTableTextSection section)
	{
		int common = Rows.Count < section.Rows.Count ? Rows.Count : section.Rows.Count;

		for (int i = 0; i < common; i++)
			Rows[i].Update(section.Rows[i]);

		while (Rows.Count > section.Rows.Count)
			Rows.RemoveAt(Rows.Count - 1);

		for (int i = common; i < section.Rows.Count; i++)
			Rows.Add(new StringTableRowViewModel(_owner, this, section.Rows[i]));

		OnPropertyChanged(nameof(RowCount));

		if (SelectedRow is not null && !Rows.Contains(SelectedRow))
			SelectedRow = Rows.LastOrDefault();
	}

	private bool MatchesFilter(object item)
	{
		string filter = _owner.FilterText.Trim();

		return item is not StringTableRowViewModel row
			|| filter.Length == 0
			|| row.Text.Contains(filter, StringComparison.OrdinalIgnoreCase)
			|| row.Hex.Contains(filter, StringComparison.OrdinalIgnoreCase)
			|| row.Id.ToString(CultureInfo.InvariantCulture) == filter;
	}
}
