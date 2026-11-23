using Nickelony.CodeKit.Editor.Output;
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
/// <param name="LinkStart">The offset in <paramref name="Text"/> where the link to <paramref name="Target"/> starts.</param>
/// <param name="LinkLength">The length of the link; zero for a line with no target.</param>
/// <param name="IsSeparator">Whether the line only marks the start of a build.</param>
internal sealed record OutputLine(string Text, DiagnosticSeverity Severity, OutputFileTarget? Target, int LinkStart = 0, int LinkLength = 0, bool IsSeparator = false);

/// <summary>
/// The output of the project (plan phase 7, Output): the lines that the builders write, as a model the Compiler Output pane shows.
/// </summary>
/// <remarks>
/// <para>
/// A line keeps the first file link that <see cref="OutputLinkScanner"/> finds in its text, with its place in the line, so a click on the link goes to the place. A text
/// with line breaks is stored as one line for each row, so a row of the pane is one line of this list. A build starts with a separator line that carries its time. The list
/// is capped, so a long session cannot grow without bound. The service belongs to the UI thread.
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
	/// Appends a line, or one line for each row of a text with line breaks.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="severity">The severity.</param>
	public void Append(string text, DiagnosticSeverity severity = DiagnosticSeverity.Information)
	{
		ArgumentNullException.ThrowIfNull(text);

		foreach (string row in text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None))
			AppendRow(row, severity);

		Trim();
	}

	/// <summary>
	/// Appends the line that starts a build: an empty line when there is output above it, then the title.
	/// </summary>
	/// <param name="title">The title, which names the build and its time.</param>
	public void BeginSection(string title)
	{
		ArgumentNullException.ThrowIfNull(title);

		if (Lines.Count > 0)
			Lines.Add(new OutputLine(string.Empty, DiagnosticSeverity.Information, null));

		Lines.Add(new OutputLine("-- " + title + " --", DiagnosticSeverity.Information, null, IsSeparator: true));

		Trim();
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

	private void AppendRow(string text, DiagnosticSeverity severity)
	{
		OutputLink? link = _scanner.Scan(text).FirstOrDefault(static candidate => candidate.Target is OutputFileTarget);

		Lines.Add(link is { } found
			? new OutputLine(text, severity, (OutputFileTarget)found.Target, found.Start, found.Length)
			: new OutputLine(text, severity, null));
	}

	private void Trim()
	{
		while (Lines.Count > MaxLines)
			Lines.RemoveAt(0);
	}
}
