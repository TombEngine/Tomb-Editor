using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Text.RegularExpressions;

namespace TombLib.Scripting.Editing;

/// <summary>
/// Builds the text edits and workspace edits that language writers produce from a document snapshot. A writer never touches
/// a live editor: it reads a snapshot and returns an edit that the host applies in one undo step.
/// </summary>
public static class SnapshotEdits
{
	/// <summary>
	/// Converts an offset of a snapshot to a line and character position.
	/// </summary>
	/// <param name="snapshot">The text the offset refers to.</param>
	/// <param name="offset">The offset, from <c>0</c> to the length of the text.</param>
	/// <returns>The zero-based line and UTF-16 character position.</returns>
	public static TextPosition GetPosition(ITextSnapshot snapshot, int offset)
	{
		ITextLine line = snapshot.GetLineByOffset(offset);

		return new TextPosition(line.LineNumber - 1, offset - line.Offset);
	}

	/// <summary>
	/// Creates the edit that inserts text at an offset.
	/// </summary>
	/// <param name="snapshot">The text the offset refers to.</param>
	/// <param name="offset">The offset, from <c>0</c> to the length of the text.</param>
	/// <param name="text">The text to insert.</param>
	/// <returns>An edit over an empty range.</returns>
	public static TextEdit Insert(ITextSnapshot snapshot, int offset, string text)
	{
		TextPosition position = GetPosition(snapshot, offset);

		return new TextEdit(new TextPositionRange(position, position), text);
	}

	/// <summary>
	/// Creates the edit that replaces the first line for which <paramref name="replacementSelector"/> returns text.
	/// </summary>
	/// <param name="snapshot">The text to scan.</param>
	/// <param name="replacementSelector">
	/// Gets the new text of a line from its current text (without the line terminator), or <see langword="null"/> to skip the line.
	/// </param>
	/// <returns>
	/// An edit that replaces the text of the line (the terminator stays), or <see langword="null"/> when no line matches or the
	/// replacement equals the current text.
	/// </returns>
	public static TextEdit? ReplaceFirstMatchingLine(ITextSnapshot snapshot, Func<string, string?> replacementSelector)
	{
		foreach (ITextLine line in snapshot.Lines)
		{
			string lineText = snapshot.GetText(line.Offset, line.Length);

			if (replacementSelector(lineText) is not { } replacement)
				continue;

			if (string.Equals(replacement, lineText, StringComparison.Ordinal))
				return null;

			int lineIndex = line.LineNumber - 1;
			var range = new TextPositionRange(new TextPosition(lineIndex, 0), new TextPosition(lineIndex, line.Length));

			return new TextEdit(range, replacement);
		}

		return null;
	}

	/// <summary>
	/// Creates the edit that renames a named entry in the first line that holds it: the line must match a pattern, the name
	/// that <paramref name="extractName"/> reads from it must equal the old name, and the old name is then replaced in the line.
	/// </summary>
	/// <param name="snapshot">The text to scan.</param>
	/// <param name="lineRegex">The pattern that selects the candidate lines, for example a <c>title:</c> property.</param>
	/// <param name="extractName">Reads the name of an entry from the text of a candidate line, comments removed.</param>
	/// <param name="oldName">The name to replace.</param>
	/// <param name="newName">The new name.</param>
	/// <returns>An edit that rewrites the line, or <see langword="null"/> when no candidate line holds <paramref name="oldName"/>.</returns>
	/// <exception cref="ArgumentException"><paramref name="oldName"/> is <see langword="null"/> or empty.</exception>
	public static TextEdit? RenameFirstMatchingLine(ITextSnapshot snapshot, Regex lineRegex, Func<string, string> extractName, string oldName, string newName)
	{
		ArgumentException.ThrowIfNullOrEmpty(oldName);

		return ReplaceFirstMatchingLine(snapshot, lineText => lineRegex.IsMatch(lineText) && extractName(lineText) == oldName ? lineText.Replace(oldName, newName) : null);
	}

	/// <summary>
	/// Creates the edit that deletes whole lines, their line breaks included, so no empty line is left where they were.
	/// </summary>
	/// <param name="snapshot">The text the lines refer to.</param>
	/// <param name="firstLineNumber">The number of the first line, from <c>1</c>.</param>
	/// <param name="lastLineNumber">The number of the last line.</param>
	/// <returns>The edit. Lines at the end of the text take the line break above them, because the last line has none of its own.</returns>
	public static TextEdit DeleteLines(ITextSnapshot snapshot, int firstLineNumber, int lastLineNumber)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(firstLineNumber, 1);
		ArgumentOutOfRangeException.ThrowIfLessThan(lastLineNumber, firstLineNumber);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(lastLineNumber, snapshot.LineCount);

		if (lastLineNumber < snapshot.LineCount)
			return new TextEdit(new TextPositionRange(new TextPosition(firstLineNumber - 1, 0), new TextPosition(lastLineNumber, 0)), string.Empty);

		TextPosition start = firstLineNumber > 1
			? new TextPosition(firstLineNumber - 2, snapshot.GetLineByNumber(firstLineNumber - 1).Length)
			: new TextPosition(0, 0);

		return new TextEdit(new TextPositionRange(start, new TextPosition(lastLineNumber - 1, snapshot.GetLineByNumber(lastLineNumber).Length)), string.Empty);
	}

	/// <summary>
	/// Creates the edit that deletes a block of lines with one of the blank lines that set it off from its neighbors: the one above it, or the one below it when there is none above. It takes back a
	/// block that was appended on lines of its own.
	/// </summary>
	/// <param name="snapshot">The text the lines refer to.</param>
	/// <param name="firstLineNumber">The number of the first line of the block, from <c>1</c>.</param>
	/// <param name="lastLineNumber">The number of its last line.</param>
	/// <returns>The edit.</returns>
	public static TextEdit DeleteBlock(ITextSnapshot snapshot, int firstLineNumber, int lastLineNumber)
	{
		if (firstLineNumber > 1 && IsBlank(snapshot, firstLineNumber - 1))
			return DeleteLines(snapshot, firstLineNumber - 1, lastLineNumber);

		return lastLineNumber < snapshot.LineCount && IsBlank(snapshot, lastLineNumber + 1)
			? DeleteLines(snapshot, firstLineNumber, lastLineNumber + 1)
			: DeleteLines(snapshot, firstLineNumber, lastLineNumber);
	}

	private static bool IsBlank(ITextSnapshot snapshot, int lineNumber)
	{
		ITextLine line = snapshot.GetLineByNumber(lineNumber);

		return string.IsNullOrWhiteSpace(snapshot.GetText(line.Offset, line.Length));
	}

	/// <summary>
	/// Wraps one text edit of a file in a workspace edit.
	/// </summary>
	/// <param name="documentUri">The file the edit applies to.</param>
	/// <param name="edit">The edit, or <see langword="null"/> when the writer had nothing to change.</param>
	/// <returns>The workspace edit, or <see langword="null"/> when <paramref name="edit"/> is <see langword="null"/>.</returns>
	public static WorkspaceEdit? ToWorkspaceEdit(DocumentUri documentUri, TextEdit? edit)
		=> edit is null ? null : WorkspaceEdit.ForDocument(documentUri, [edit]);
}
