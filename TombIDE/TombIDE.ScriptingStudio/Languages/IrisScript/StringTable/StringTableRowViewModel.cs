using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.CodeKit.Text.Diagnostics;
using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Icons;
using TombLib.Scripting.IrisScript.StringTables;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

/// <summary>
/// One row of a section of the string table: its id, the hexadecimal id, and the string, which a commit of the cell hands to the owner.
/// </summary>
internal sealed class StringTableRowViewModel : ObservableObject
{
	private readonly StringTableViewModel _owner;

	private int _id;
	private string _hex = string.Empty;
	private string _text = string.Empty;
	private DiagnosticSeverity? _severity;
	private string _diagnosticText = string.Empty;

	/// <summary>
	/// Initializes a new instance of the <see cref="StringTableRowViewModel"/> class.
	/// </summary>
	/// <param name="owner">The table that takes the commits of the cell.</param>
	/// <param name="section">The section the row belongs to.</param>
	/// <param name="row">The row of the parsed table.</param>
	public StringTableRowViewModel(StringTableViewModel owner, StringTableSectionViewModel section, IrisScriptStringTableTextRow row)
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
	public bool IsNull => _text == IrisScriptStringTableText.NullValue;

	/// <summary>
	/// Gets the worst severity of the diagnostics at the line of the row, or <see langword="null"/> when the row has none.
	/// </summary>
	public DiagnosticSeverity? Severity => _severity;

	/// <summary>
	/// Gets a value indicating whether a diagnostic is at the line of the row.
	/// </summary>
	public bool HasDiagnostic => _severity is not null;

	/// <summary>
	/// Gets the messages of the diagnostics of the row, one for each line, for the tooltip.
	/// </summary>
	public string DiagnosticText => _diagnosticText;

	/// <summary>
	/// Gets the icon of the worst diagnostic of the row.
	/// </summary>
	public StudioIcon Icon => _severity is { } severity ? SymbolIcons.For(severity) : StudioIcon.Text;

	/// <summary>
	/// Gets a value indicating whether the row has an error.
	/// </summary>
	public bool HasError => _severity == DiagnosticSeverity.Error;

	/// <summary>
	/// Gets a value indicating whether the row has a warning and no error.
	/// </summary>
	public bool HasWarning => _severity == DiagnosticSeverity.Warning;

	/// <summary>
	/// Marks the row with the diagnostics at its line.
	/// </summary>
	/// <param name="diagnostics">The diagnostics at the line of the row; none clears the mark.</param>
	public void SetDiagnostics(IReadOnlyList<StringTableDiagnostic> diagnostics)
	{
		DiagnosticSeverity? severity = diagnostics.Count == 0 ? null : SeverityRanking.Worst(diagnostics.Select(static diagnostic => diagnostic.Severity));
		string text = string.Join(Environment.NewLine, diagnostics.Select(static diagnostic => diagnostic.Message));

		if (_severity == severity && _diagnosticText == text)
			return;

		_severity = severity;
		_diagnosticText = text;

		OnPropertyChanged(nameof(Severity));
		OnPropertyChanged(nameof(HasDiagnostic));
		OnPropertyChanged(nameof(DiagnosticText));
		OnPropertyChanged(nameof(Icon));
		OnPropertyChanged(nameof(HasError));
		OnPropertyChanged(nameof(HasWarning));
	}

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
	public void Update(IrisScriptStringTableTextRow row)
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
