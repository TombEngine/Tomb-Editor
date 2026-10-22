using System;
using System.Collections.Generic;

namespace TombLib.Scripting.Lua.Editing;

/// <summary>
/// One line of a text, with its start offset and the line terminator that ended it (empty for the last line).
/// </summary>
internal readonly record struct LuaIndentationTextLine(int StartOffset, string Content, string Terminator);

/// <summary>
/// Reads the leading whitespace and the lines of a text for the Lua indentation rules.
/// </summary>
internal static class LuaIndentationText
{
	/// <summary>
	/// Returns the run of spaces and tabs at the start of <paramref name="text"/>.
	/// </summary>
	public static string GetLeadingWhitespace(string? text)
		=> string.IsNullOrEmpty(text) ? string.Empty : text[..GetLeadingWhitespaceLength(text)];

	/// <summary>
	/// Returns the length of the run of spaces and tabs at the start of <paramref name="text"/>.
	/// </summary>
	public static int GetLeadingWhitespaceLength(string? text)
	{
		if (string.IsNullOrEmpty(text))
			return 0;

		int length = 0;

		while (length < text.Length && text[length] is ' ' or '\t')
			length++;

		return length;
	}

	/// <summary>
	/// Returns whether <paramref name="text"/> contains a carriage return or a line feed.
	/// </summary>
	public static bool ContainsLineBreak(string text)
		=> text.AsSpan().IndexOfAny('\r', '\n') >= 0;

	/// <summary>
	/// Splits <paramref name="text"/> into lines; CR LF, CR and LF each end a line, and the terminator stays with its line.
	/// </summary>
	public static IReadOnlyList<LuaIndentationTextLine> SplitLines(string text)
	{
		var lines = new List<LuaIndentationTextLine>();
		int lineStart = 0;

		for (int i = 0; i < text.Length; i++)
		{
			char character = text[i];

			if (character is not ('\r' or '\n'))
				continue;

			int terminatorLength = character == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1;
			lines.Add(new LuaIndentationTextLine(lineStart, text[lineStart..i], text.Substring(i, terminatorLength)));
			i += terminatorLength - 1;
			lineStart = i + 1;
		}

		lines.Add(new LuaIndentationTextLine(lineStart, text[lineStart..], string.Empty));
		return lines;
	}
}
