using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.Linq;
using TombLib.Scripting.ClassicScript.StringTables;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript.StringTable;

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
	public StringTableSectionViewModel(StringTableViewModel owner, ClassicScriptStringTableTextSection section)
	{
		_owner = owner;
		Name = section.Name;
		IsExtraNg = section.IsExtraNg;

		foreach (ClassicScriptStringTableTextRow row in section.Rows)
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
	/// Takes the rows of the parsed section: a row that stays is updated in place, so the grid keeps its selection, its scroll position and an edit in progress.
	/// </summary>
	/// <param name="section">The section of the parsed table.</param>
	public void Update(ClassicScriptStringTableTextSection section)
	{
		int common = Rows.Count < section.Rows.Count ? Rows.Count : section.Rows.Count;

		for (int i = 0; i < common; i++)
			Rows[i].Update(section.Rows[i]);

		while (Rows.Count > section.Rows.Count)
			Rows.RemoveAt(Rows.Count - 1);

		for (int i = common; i < section.Rows.Count; i++)
			Rows.Add(new StringTableRowViewModel(_owner, this, section.Rows[i]));

		if (SelectedRow is not null && !Rows.Contains(SelectedRow))
			SelectedRow = Rows.LastOrDefault();
	}
}
