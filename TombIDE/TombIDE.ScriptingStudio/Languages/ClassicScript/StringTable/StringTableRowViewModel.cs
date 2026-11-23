using CommunityToolkit.Mvvm.ComponentModel;
using TombLib.Scripting.ClassicScript.StringTables;

namespace TombIDE.ScriptingStudio.Languages.ClassicScript.StringTable;

/// <summary>
/// One row of a section of the string table: its id, the hexadecimal id, and the string, which a commit of the cell hands to the owner.
/// </summary>
internal sealed class StringTableRowViewModel : ObservableObject
{
	private readonly StringTableViewModel _owner;

	private int _id;
	private string _hex = string.Empty;
	private string _text = string.Empty;

	/// <summary>
	/// Initializes a new instance of the <see cref="StringTableRowViewModel"/> class.
	/// </summary>
	/// <param name="owner">The table that takes the commits of the cell.</param>
	/// <param name="section">The section the row belongs to.</param>
	/// <param name="row">The row of the parsed table.</param>
	public StringTableRowViewModel(StringTableViewModel owner, StringTableSectionViewModel section, ClassicScriptStringTableTextRow row)
	{
		_owner = owner;
		Section = section;

		Update(row);
	}

	/// <summary>
	/// Gets the section the row belongs to.
	/// </summary>
	public StringTableSectionViewModel Section { get; }

	/// <summary>
	/// Gets the id of the string.
	/// </summary>
	public int Id => _id;

	/// <summary>
	/// Gets the hexadecimal id.
	/// </summary>
	public string Hex => _hex;

	/// <summary>
	/// Gets a value indicating whether the row holds no string.
	/// </summary>
	public bool IsNull => _text == ClassicScriptStringTableText.NullValue;

	/// <summary>
	/// Gets or sets the string. A set is the commit of the cell: the owner turns it into a change of the document, and the cell shows what the document holds.
	/// </summary>
	public string Text
	{
		get => _text;
		set => _owner.CommitValue(this, value);
	}

	/// <summary>
	/// Takes the values of the row of the parsed table.
	/// </summary>
	/// <param name="row">The row.</param>
	public void Update(ClassicScriptStringTableTextRow row)
	{
		_ = SetProperty(ref _id, row.Id, nameof(Id));
		_ = SetProperty(ref _hex, row.Hex, nameof(Hex));

		if (SetProperty(ref _text, row.Value, nameof(Text)))
			OnPropertyChanged(nameof(IsNull));
	}

	/// <summary>
	/// Shows the string the row holds again, after a commit that changed nothing or was refused.
	/// </summary>
	public void Refresh()
		=> OnPropertyChanged(nameof(Text));
}
