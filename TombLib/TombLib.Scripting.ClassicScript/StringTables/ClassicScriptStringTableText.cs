using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace TombLib.Scripting.ClassicScript.StringTables;

/// <summary>
/// A string table with the places of its rows in the source text, and the minimal text edits that change one row (plan phase 6, string table editor).
/// </summary>
/// <remarks>
/// <para>
/// The document is the text: an editor of the table shows these rows and, for a change, takes one <see cref="ClassicScriptStringTableEdit"/>, which
/// replaces only the span of the row it concerns. Comments, blank lines, unknown spacing and the line endings of the rest of the file stay as they
/// are, which a rewrite through <see cref="ClassicScriptStringTableWriter"/> would not keep. A text that the
/// <see cref="ClassicScriptStringTableParser"/> reports a diagnostic for has no sections here and no edits (<see cref="IsValid"/> is
/// <see langword="false"/>).
/// </para>
/// </remarks>
public sealed class ClassicScriptStringTableText
{
	/// <summary>
	/// The text that a row holds when it has no string (the engine reads it as an unused slot).
	/// </summary>
	public const string NullValue = "NULL";

	private readonly string _text;

	private ClassicScriptStringTableText(
		string text,
		IReadOnlyList<ClassicScriptStringTableDiagnostic> diagnostics,
		IReadOnlyList<ClassicScriptStringTableTextSection> sections,
		string newLine)
	{
		_text = text;
		Diagnostics = diagnostics;
		Sections = sections;
		NewLine = newLine;
	}

	/// <summary>
	/// Gets the diagnostics of the text; none when the text is a string table.
	/// </summary>
	public IReadOnlyList<ClassicScriptStringTableDiagnostic> Diagnostics { get; }

	/// <summary>
	/// Gets a value indicating whether the text is a string table that can be edited.
	/// </summary>
	public bool IsValid => Diagnostics.Count == 0;

	/// <summary>
	/// Gets the sections in source order; empty when the text is not valid.
	/// </summary>
	public IReadOnlyList<ClassicScriptStringTableTextSection> Sections { get; }

	/// <summary>
	/// Gets the line ending that a new line of an edit uses: the first one of the text, or CRLF for a text without any.
	/// </summary>
	public string NewLine { get; }

	/// <summary>
	/// Parses a text and finds the place of every row.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The table with its places.</returns>
	public static ClassicScriptStringTableText Parse(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		ClassicScriptStringTableParseResult parsed = ClassicScriptStringTableParser.Parse(text);
		string newLine = FindNewLine(text);

		if (!parsed.IsSuccess)
			return new ClassicScriptStringTableText(text, parsed.Diagnostics, [], newLine);

		return new ClassicScriptStringTableText(text, [], Scan(text), newLine);
	}

	/// <summary>
	/// Makes the edit that gives a row another string.
	/// </summary>
	/// <remarks>
	/// The edit replaces the content of the row only. The spacing of the row is the parser's: the white space in front of a row is part of its value (and is replaced with it),
	/// and so is trailing white space that no comment follows; the white space between the value and a comment, the comment, the other rows and the line endings stay.
	/// </remarks>
	/// <param name="sectionIndex">The index of the section.</param>
	/// <param name="rowIndex">The index of the row in the section.</param>
	/// <param name="value">The new string; an empty or blank one, or one that starts with <c>[</c> (after any white space), becomes <see cref="NullValue"/>.</param>
	/// <returns>The edit.</returns>
	public ClassicScriptStringTableEdit SetValue(int sectionIndex, int rowIndex, string value)
	{
		ClassicScriptStringTableTextRow row = Section(sectionIndex).Rows[rowIndex];

		return new ClassicScriptStringTableEdit(row.ContentStart, row.ContentLength, Escape(Normalize(value)));
	}

	/// <summary>
	/// Makes the edit that adds a row at the end of an ExtraNG section, with the id after the last one.
	/// </summary>
	/// <param name="sectionIndex">The index of the section.</param>
	/// <param name="value">The string of the row.</param>
	/// <returns>The edit.</returns>
	/// <exception cref="InvalidOperationException">The section is not an ExtraNG section.</exception>
	public ClassicScriptStringTableEdit AddRow(int sectionIndex, string value = NullValue)
	{
		ClassicScriptStringTableTextSection section = Section(sectionIndex);

		if (!section.IsExtraNg)
			throw new InvalidOperationException("Only an ExtraNG section takes new rows.");

		int id = section.Rows.Count == 0 ? 0 : section.Rows[^1].Id + 1;
		string line = $"{id.ToString(CultureInfo.InvariantCulture)}: {Escape(Normalize(value))}";

		// The row goes after the last line of the section that holds a row, else after the header; the new line starts with a line ending, so a file
		// without a line ending at its end gets none it did not have.
		int insertAt = section.Rows.Count == 0 ? section.HeaderLineEnd : section.Rows[^1].LineEnd;

		return new ClassicScriptStringTableEdit(insertAt, 0, NewLine + line);
	}

	/// <summary>
	/// Makes the edit that removes the last row of an ExtraNG section, with its line.
	/// </summary>
	/// <param name="sectionIndex">The index of the section.</param>
	/// <returns>The edit.</returns>
	/// <exception cref="InvalidOperationException">The section is not an ExtraNG section or has no row.</exception>
	public ClassicScriptStringTableEdit RemoveLastRow(int sectionIndex)
	{
		ClassicScriptStringTableTextSection section = Section(sectionIndex);

		if (!section.IsExtraNg || section.Rows.Count == 0)
			throw new InvalidOperationException("Only the last row of an ExtraNG section can be removed.");

		ClassicScriptStringTableTextRow row = section.Rows[^1];

		// The line ending before the line goes with it, so what follows the line keeps its own.
		return new ClassicScriptStringTableEdit(row.LineStart - row.PrecedingNewLineLength, row.LineEnd - row.LineStart + row.PrecedingNewLineLength, string.Empty);
	}

	/// <summary>
	/// Gets the text with an edit applied.
	/// </summary>
	/// <param name="edit">An edit made by this table.</param>
	/// <returns>The new text.</returns>
	public string Apply(ClassicScriptStringTableEdit edit)
		=> edit.ApplyTo(_text);

	/// <summary>
	/// Escapes a string the way the file stores it: <c>;</c> as <c>\x3B</c> and a line ending as <c>\n</c>.
	/// </summary>
	/// <param name="value">The string.</param>
	/// <returns>The text of the line.</returns>
	public static string Escape(string value)
	{
		ArgumentNullException.ThrowIfNull(value);

		return value
			.Replace("\r\n", "\n", StringComparison.Ordinal)
			.Replace('\r', '\n')
			.Replace("\n", "\\n", StringComparison.Ordinal)
			.Replace(";", "\\x3B", StringComparison.Ordinal);
	}

	/// <summary>
	/// Gets the hexadecimal text of an id, as the first column pair of the old editor showed it: <c>$</c> and 4 digits, 3 for an ExtraNG row.
	/// </summary>
	/// <param name="id">The id.</param>
	/// <param name="digits">How many digits at least.</param>
	/// <returns>The text.</returns>
	public static string GetHex(int id, int digits)
		=> "$" + id.ToString("X", CultureInfo.InvariantCulture).PadLeft(digits, '0');

	// The parser trims a line before it reads it, so a value that starts with white space and then a bracket would read as a section header and move every
	// row after it into a new section: it is stored as the null value, as one that starts with the bracket is.
	private static string Normalize(string value)
		=> string.IsNullOrWhiteSpace(value) || value.TrimStart().StartsWith('[') ? NullValue : value;

	private ClassicScriptStringTableTextSection Section(int index)
	{
		if (!IsValid)
			throw new InvalidOperationException("The text is not a string table.");

		return Sections[index];
	}

	private static string FindNewLine(string text)
	{
		int index = text.AsSpan().IndexOfAny('\r', '\n');

		if (index < 0)
			return "\r\n";

		if (text[index] == '\n')
			return "\n";

		return index + 1 < text.Length && text[index + 1] == '\n' ? "\r\n" : "\r";
	}

	// The text is valid here: every line is a comment, a section header, or a row of the section above it.
	private static ReadOnlyCollection<ClassicScriptStringTableTextSection> Scan(string text)
	{
		var sections = new List<ClassicScriptStringTableTextSection>();
		var rows = new List<ClassicScriptStringTableTextRow>();
		string? name = null;
		bool isExtraNg = false;
		int headerLineEnd = 0;
		int normalCount = 0;
		int sectionFirstId = 0;
		int precedingNewLine = 0;
		int lineStart = 0;

		void CloseSection()
		{
			if (name is null)
				return;

			sections.Add(new ClassicScriptStringTableTextSection(name, isExtraNg, headerLineEnd, sectionFirstId, rows.ToArray()));
			rows.Clear();
		}

		while (lineStart <= text.Length)
		{
			int lineEnd = text.AsSpan(lineStart).IndexOfAny('\r', '\n');
			lineEnd = lineEnd < 0 ? text.Length : lineStart + lineEnd;

			string line = text[lineStart..lineEnd];
			string trimmed = line.Trim();

			if (trimmed.StartsWith('['))
			{
				CloseSection();

				name = trimmed[1..^1].Trim();
				isExtraNg = name.Equals("ExtraNG", StringComparison.OrdinalIgnoreCase);
				headerLineEnd = lineEnd;
				sectionFirstId = normalCount;
			}
			else if (name is not null)
			{
				int comment = line.IndexOf(';', StringComparison.Ordinal);
				string content = comment >= 0 ? line[..comment].TrimEnd() : line;

				if (!string.IsNullOrWhiteSpace(content))
				{
					rows.Add(CreateRow(content, lineStart, lineEnd, precedingNewLine, isExtraNg, sectionFirstId + rows.Count));

					if (!isExtraNg)
						normalCount++;
				}
			}

			if (lineEnd >= text.Length)
				break;

			precedingNewLine = text[lineEnd] == '\r' && lineEnd + 1 < text.Length && text[lineEnd + 1] == '\n' ? 2 : 1;
			lineStart = lineEnd + precedingNewLine;
		}

		CloseSection();

		return new ReadOnlyCollection<ClassicScriptStringTableTextSection>(sections);
	}

	private static ClassicScriptStringTableTextRow CreateRow(string content, int lineStart, int lineEnd, int precedingNewLine, bool isExtraNg, int runningId)
	{
		if (!isExtraNg)
			return new ClassicScriptStringTableTextRow(runningId, GetHex(runningId, 4), Decode(content), lineStart, content.Length, lineStart, lineEnd, precedingNewLine);

		int colon = content.IndexOf(':', StringComparison.Ordinal);
		int id = int.Parse(content[..colon].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture);
		int valueStart = colon + 1;

		while (valueStart < content.Length && char.IsWhiteSpace(content[valueStart]))
			valueStart++;

		return new ClassicScriptStringTableTextRow(id, GetHex(id, 3), Decode(content[valueStart..]), lineStart + valueStart, content.Length - valueStart, lineStart, lineEnd, precedingNewLine);
	}

	private static string Decode(string value)
		=> value.Replace("\\x3B", ";", StringComparison.Ordinal).Replace("\\n", "\n", StringComparison.Ordinal);
}

/// <summary>
/// A change of a text: the span at <see cref="Offset"/> of <see cref="Length"/> characters becomes <see cref="NewText"/>.
/// </summary>
/// <param name="Offset">The offset of the span, from the start of the text.</param>
/// <param name="Length">The length of the span; zero inserts.</param>
/// <param name="NewText">The text that takes the place of the span.</param>
public readonly record struct ClassicScriptStringTableEdit(int Offset, int Length, string NewText)
{
	/// <summary>
	/// Applies the edit.
	/// </summary>
	/// <param name="text">The text the edit was made for.</param>
	/// <returns>The new text.</returns>
	public string ApplyTo(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		return string.Concat(text.AsSpan(0, Offset), NewText, text.AsSpan(Offset + Length));
	}
}

/// <summary>
/// A section of a string table with the place of its rows.
/// </summary>
public sealed class ClassicScriptStringTableTextSection
{
	internal ClassicScriptStringTableTextSection(string name, bool isExtraNg, int headerLineEnd, int firstId, IReadOnlyList<ClassicScriptStringTableTextRow> rows)
	{
		Name = name;
		IsExtraNg = isExtraNg;
		HeaderLineEnd = headerLineEnd;
		FirstId = firstId;
		Rows = rows;
	}

	/// <summary>
	/// Gets the name of the section without brackets.
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// Gets a value indicating whether the rows of the section carry their own ids and may be added and removed.
	/// </summary>
	public bool IsExtraNg { get; }

	/// <summary>
	/// Gets the id of the first row of a normal section: the strings of the sections before it come first.
	/// </summary>
	public int FirstId { get; }

	/// <summary>
	/// Gets the rows in source order.
	/// </summary>
	public IReadOnlyList<ClassicScriptStringTableTextRow> Rows { get; }

	internal int HeaderLineEnd { get; }
}

/// <summary>
/// A row of a string table with its place in the text.
/// </summary>
public sealed class ClassicScriptStringTableTextRow
{
	internal ClassicScriptStringTableTextRow(int id, string hex, string value, int contentStart, int contentLength, int lineStart, int lineEnd, int precedingNewLineLength)
	{
		Id = id;
		Hex = hex;
		Value = value;
		ContentStart = contentStart;
		ContentLength = contentLength;
		LineStart = lineStart;
		LineEnd = lineEnd;
		PrecedingNewLineLength = precedingNewLineLength;
	}

	/// <summary>
	/// Gets the id of the string: the running number of a normal row, the written one of an ExtraNG row.
	/// </summary>
	public int Id { get; }

	/// <summary>
	/// Gets the hexadecimal text of the id.
	/// </summary>
	public string Hex { get; }

	/// <summary>
	/// Gets the string, with its escapes decoded.
	/// </summary>
	public string Value { get; }

	/// <summary>
	/// Gets a value indicating whether the row holds no string.
	/// </summary>
	public bool IsNull => Value == ClassicScriptStringTableText.NullValue;

	internal int ContentStart { get; }

	internal int ContentLength { get; }

	internal int LineStart { get; }

	internal int LineEnd { get; }

	internal int PrecedingNewLineLength { get; }
}
