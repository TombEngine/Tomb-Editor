using Nickelony.CodeKit.Editor.Output;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using TombLib.Scripting.Building;

namespace TombIDE.ScriptingStudio.Features.Output;

/// <summary>
/// One line of the output list: the text, its severity and the place it names, if it names one.
/// </summary>
/// <param name="Text">The text of the line.</param>
/// <param name="Severity">The severity, which gives the line its colour.</param>
/// <param name="Target">The file and position the line names (<c>file(line)</c>), which a click opens as text, or <see langword="null"/>.</param>
/// <param name="LinkStart">The offset in <paramref name="Text"/> where the link starts.</param>
/// <param name="LinkLength">The length of the link; zero for a line with no link.</param>
/// <param name="IsSeparator">Whether the line only marks the start of a build.</param>
/// <param name="RevealPath">The file that a click shows in its folder (a file that is no text, such as the <c>Script.dat</c> that a build published), or <see langword="null"/>.</param>
internal sealed record OutputLine(
	string Text,
	DiagnosticSeverity Severity,
	OutputFileTarget? Target,
	int LinkStart = 0,
	int LinkLength = 0,
	bool IsSeparator = false,
	string? RevealPath = null)
{
	/// <summary>
	/// Gets a value indicating whether a part of the line is a link: to a file that opens as text, or to one that is shown in its folder.
	/// </summary>
	public bool HasLink => LinkLength > 0 && (Target is not null || RevealPath is not null);
}

/// <summary>
/// The output of the project (plan phase 7, Output): the lines that the builders write, as a model the Compiler Output pane shows.
/// </summary>
/// <remarks>
/// <para>
/// The output belongs to the latest build: it starts with a header line that carries the time (<see cref="BeginBuild"/>), which clears what stood there before, as the WinForms
/// studio and Visual Studio do. A line that a builder gives with the file and the line it is about (<see cref="ScriptBuildOutputLine.SourceFile"/>) links to that place, whatever
/// its text looks like and wherever the path has spaces; a file that the build produced links to its folder, never to a text view. Any other line keeps the first file link that
/// <see cref="OutputLinkScanner"/> finds in its text, and a link to a file that is no text is a link to its folder too. A text with line breaks is stored as one line for each
/// row, so a row of the pane is one line of this list. The list has a cap as a safety limit, so a runaway builder cannot grow it without bound. The service belongs to the UI
/// thread.
/// </para>
/// </remarks>
internal sealed class OutputService
{
	/// <summary>
	/// The most lines the list keeps; when it is over, the oldest are dropped in one block.
	/// </summary>
	public const int MaxLines = 20000;

	/// <summary>
	/// The number of lines under <see cref="MaxLines"/> that a trim leaves, so the next trim is that many lines away.
	/// </summary>
	public const int TrimSlack = 1000;

	// The files that a build writes and no text view can show.
	private static readonly HashSet<string> s_binaryExtensions = new(StringComparer.OrdinalIgnoreCase)
	{
		".dat", ".exe", ".dll", ".bin", ".pdb", ".tr2", ".tr3", ".tr4", ".trc", ".tr5", ".phd", ".wad", ".wad2", ".prj", ".prj2", ".sam", ".sfx", ".zip", ".png", ".jpg", ".jpeg", ".bmp", ".tga", ".dds", ".wav", ".mp3", ".ogg"
	};

	private readonly OutputLinkScanner _scanner;
	private readonly LineCollection _lines = [];
	private readonly Dictionary<string, bool> _existing = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _spellings = new(StringComparer.OrdinalIgnoreCase);
	private readonly Func<string, string> _inWorkspaceSpelling;

	/// <summary>
	/// Initializes a new instance of the <see cref="OutputService"/> class.
	/// </summary>
	/// <param name="scannerOptions">The options of the link scanner, whose folders resolve a relative path, or <see langword="null"/> for none.</param>
	/// <param name="inWorkspaceSpelling">Gives the spelling of the workspace for a path, so a place of the output is found by the tab of the file; <see langword="null"/> keeps the path as written.</param>
	public OutputService(OutputLinkScannerOptions? scannerOptions = null, Func<string, string>? inWorkspaceSpelling = null)
	{
		_scanner = new OutputLinkScanner(scannerOptions);
		_inWorkspaceSpelling = inWorkspaceSpelling ?? (static path => path);
	}

	/// <summary>
	/// Occurs when the lines were cleared, so a view can reset what it shows besides the collection.
	/// </summary>
	public event EventHandler? Cleared;

	/// <summary>
	/// Gets the lines.
	/// </summary>
	public ObservableCollection<OutputLine> Lines => _lines;

	/// <summary>
	/// Appends a line, or one line for each row of a text with line breaks.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="severity">The severity.</param>
	public void Append(string text, DiagnosticSeverity severity = DiagnosticSeverity.Information)
	{
		ArgumentNullException.ThrowIfNull(text);

		foreach (string row in SplitRows(text))
			_lines.Add(CreateLine(row, severity, null));

		Trim();
	}

	/// <summary>
	/// Appends a line of a build, with the place that its builder gave it.
	/// </summary>
	/// <param name="line">The line.</param>
	public void Append(ScriptBuildOutputLine line)
	{
		ArgumentNullException.ThrowIfNull(line);

		string[] rows = SplitRows(line.Text);

		// The place belongs to the first row.
		for (int i = 0; i < rows.Length; i++)
			_lines.Add(CreateLine(rows[i], line.Severity, i == 0 ? line : null));

		Trim();
	}

	/// <summary>
	/// Starts the output of a build: what the earlier build left is cleared, and the header line that carries the time comes first.
	/// </summary>
	/// <param name="title">The title, which names the build and its time.</param>
	public void BeginBuild(string title)
	{
		ArgumentNullException.ThrowIfNull(title);

		Clear();

		_lines.Add(new OutputLine("-- " + title + " --", DiagnosticSeverity.Information, null, IsSeparator: true));
	}

	/// <summary>
	/// Removes every line.
	/// </summary>
	public void Clear()
	{
		_existing.Clear();
		_spellings.Clear();

		if (_lines.Count == 0)
			return;

		_lines.Clear();
		Cleared?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Gets the text of the lines, one per row.
	/// </summary>
	/// <returns>The text.</returns>
	public string GetText()
		=> string.Join("\r\n", _lines.Select(static line => line.Text));

	// The line break that ends a text ends its last row; it does not start another, empty one. A blank row is a text that is empty, or one more break.
	private static string[] SplitRows(string text)
	{
		if (text.EndsWith("\r\n", StringComparison.Ordinal))
			text = text[..^2];
		else if (text.EndsWith('\n') || text.EndsWith('\r'))
			text = text[..^1];

		return text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
	}

	private OutputLine CreateLine(string text, DiagnosticSeverity severity, ScriptBuildOutputLine? place)
	{
		// A builder that names the place says where it is, so the text is not read for it.
		if (place?.OutputFile is { } produced)
			return CreateProducedLine(text, severity, produced);

		if (place?.SourceFile is { } source)
			return CreateSourceLine(text, severity, source, place.LineNumber);

		OutputLink? link = _scanner.Scan(text).FirstOrDefault(static candidate => candidate.Target is OutputFileTarget);

		if (link is not { Target: OutputFileTarget target } found)
			return new OutputLine(text, severity, null);

		// A binary file is shown in its folder: a text view would only show noise.
		return target.DocumentUri.LocalPath is { } path && s_binaryExtensions.Contains(Path.GetExtension(path))
			? new OutputLine(text, severity, null, found.Range.Offset, found.Range.Length, RevealPath: path)
			: new OutputLine(text, severity, target, found.Range.Offset, found.Range.Length);
	}

	private OutputLine CreateProducedLine(string text, DiagnosticSeverity severity, string produced)
	{
		if (!Exists(produced) || FindSpan(text, produced) is not { } span)
			return new OutputLine(text, severity, null);

		return new OutputLine(text, severity, null, span.Start, span.Length, RevealPath: produced);
	}

	private OutputLine CreateSourceLine(string text, DiagnosticSeverity severity, string source, int? lineNumber)
	{
		if (!Exists(source))
			return new OutputLine(text, severity, null);

		(int start, int length) = FindSourceSpan(text, source, lineNumber);
		TextPosition? position = lineNumber is > 0 ? new TextPosition(lineNumber.Value - 1, 0) : null;

		return new OutputLine(text, severity, new OutputFileTarget(DocumentUri.FromLocalPath(GetSpelling(source)), position), start, length);
	}

	// The words that name the place: "Line 3 of extra.txt" when the line says so, else the path, else the file name, else the whole row.
	private static (int Start, int Length) FindSourceSpan(string text, string source, int? lineNumber)
	{
		string name = Path.GetFileName(source);

		if (lineNumber is { } number && name.Length > 0)
		{
			string phrase = $"Line {number} of {name}";
			int phraseAt = text.IndexOf(phrase, StringComparison.OrdinalIgnoreCase);

			if (phraseAt >= 0)
				return (phraseAt, phrase.Length);
		}

		return FindSpan(text, source) is { } span ? span : (0, text.Length);
	}

	// The path as written, else its file name.
	private static (int Start, int Length)? FindSpan(string text, string path)
	{
		int at = text.IndexOf(path, StringComparison.OrdinalIgnoreCase);

		if (at >= 0)
			return (at, path.Length);

		string name = Path.GetFileName(path);

		at = name.Length > 0 ? text.IndexOf(name, StringComparison.OrdinalIgnoreCase) : -1;

		return at >= 0 ? (at, name.Length) : null;
	}

	// A build names the same file for every diagnostic of it, so the answer is kept until the next build.
	private bool Exists(string path)
	{
		if (_existing.TryGetValue(path, out bool exists))
			return exists;

		exists = File.Exists(path);
		_existing[path] = exists;

		return exists;
	}

	// The spelling of the workspace is read from the disk (the final path of the file), and a build names the same file for every diagnostic of it, so it is kept until the next build too.
	private string GetSpelling(string path)
	{
		if (!_spellings.TryGetValue(path, out string? spelling))
			_spellings[path] = spelling = _inWorkspaceSpelling(path);

		return spelling;
	}

	private void Trim()
	{
		if (_lines.Count > MaxLines)
			_lines.RemoveFirst(_lines.Count - (MaxLines - TrimSlack));
	}

	// The list that drops its oldest lines in one change, so a view makes one edit for them.
	private sealed class LineCollection : ObservableCollection<OutputLine>
	{
		public void RemoveFirst(int count)
		{
			CheckReentrancy();

			List<OutputLine> removed = [.. Items.Take(count)];

			((List<OutputLine>)Items).RemoveRange(0, count);

			OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
			OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
			OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, removed, 0));
		}
	}
}
