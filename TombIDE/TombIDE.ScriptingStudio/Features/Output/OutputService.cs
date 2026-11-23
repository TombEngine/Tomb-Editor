using Nickelony.CodeKit.Editor.Output;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TombIDE.ScriptingStudio.Features.Output;

/// <summary>
/// One line of the output list: the text, its severity and the place it names, if it names one.
/// </summary>
/// <param name="Text">The text of the line.</param>
/// <param name="Severity">The severity, which gives the line its colour.</param>
/// <param name="Target">The file and position the line names (<c>file(line)</c>), or <see langword="null"/>.</param>
internal sealed record OutputLine(string Text, DiagnosticSeverity Severity, OutputFileTarget? Target);

/// <summary>
/// The output of the project (plan phase 7, Output): the lines that the builders write, as a model the Compiler Output pane shows.
/// </summary>
/// <remarks>
/// <para>
/// A line keeps the first file link that <see cref="OutputLinkScanner"/> finds in its text, so a click on it goes to the place. The list is capped, so a
/// long session cannot grow without bound. The service belongs to the UI thread.
/// </para>
/// </remarks>
internal sealed class OutputService
{
	/// <summary>
	/// The most lines the list keeps; the oldest are dropped first.
	/// </summary>
	public const int MaxLines = 20000;

	private readonly OutputLinkScanner _scanner = new();

	/// <summary>
	/// Occurs when the lines were cleared, so a view can reset what it shows besides the collection.
	/// </summary>
	public event EventHandler? Cleared;

	/// <summary>
	/// Gets the lines.
	/// </summary>
	public ObservableCollection<OutputLine> Lines { get; } = [];

	/// <summary>
	/// Appends a line.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="severity">The severity.</param>
	public void Append(string text, DiagnosticSeverity severity = DiagnosticSeverity.Information)
	{
		ArgumentNullException.ThrowIfNull(text);

		OutputFileTarget? target = _scanner.Scan(text).Select(static link => link.Target).OfType<OutputFileTarget>().FirstOrDefault();

		Lines.Add(new OutputLine(text, severity, target));

		while (Lines.Count > MaxLines)
			Lines.RemoveAt(0);
	}

	/// <summary>
	/// Removes every line.
	/// </summary>
	public void Clear()
	{
		if (Lines.Count == 0)
			return;

		Lines.Clear();
		Cleared?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Gets the text of the lines, one per row.
	/// </summary>
	/// <returns>The text.</returns>
	public string GetText()
		=> string.Join("\r\n", Lines.Select(static line => line.Text));
}
