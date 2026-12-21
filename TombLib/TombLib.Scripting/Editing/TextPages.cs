using Nickelony.CodeKit.Text;
using System;

namespace TombLib.Scripting.Editing;

/// <summary>
/// One page of the lines of a text.
/// </summary>
/// <param name="Text">The lines of the page as the text holds them, each with its line terminator (the last line of the text has none).</param>
/// <param name="StartLine">The first line of the page, counted from 0.</param>
/// <param name="LineCount">The number of lines of the page.</param>
/// <param name="TotalLines">The number of lines of the whole text; an empty text has one empty line.</param>
/// <param name="NextLine">The first line after the page, or <see langword="null"/> when the page reaches the end of the text.</param>
/// <param name="IsCut">Whether the page holds only the start of its one line, because that line alone is longer than the page may be.</param>
public sealed record TextPage(string Text, int StartLine, int LineCount, int TotalLines, int? NextLine, bool IsCut);

/// <summary>
/// Cuts a text into pages of whole lines for a reader that reads a long text a part at a time, such as an agent that reads a script file.
/// </summary>
public static class TextPages
{
	/// <summary>
	/// Reads a page of the lines of a text: up to <paramref name="maxLines"/> lines from <paramref name="startLine"/>, fewer when more would be longer than
	/// <paramref name="maxCharacters"/>. The page is a piece of the text as it is, line terminators included, so the pages one after the other give the text back.
	/// </summary>
	/// <param name="text">The text. LF, CRLF and a lone CR end a line.</param>
	/// <param name="startLine">The first line to read, counted from 0; past the last line, the page is empty.</param>
	/// <param name="maxLines">The most lines of the page; at least one.</param>
	/// <param name="maxCharacters">The most characters (UTF-16 units) of the page; at least one. A first line that is longer alone is cut at this length.</param>
	/// <returns>The page, which says where the next one starts.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="startLine"/> is negative, or <paramref name="maxLines"/> or <paramref name="maxCharacters"/> is less than one.</exception>
	public static TextPage Read(string text, int startLine, int maxLines, int maxCharacters)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentOutOfRangeException.ThrowIfNegative(startLine);
		ArgumentOutOfRangeException.ThrowIfLessThan(maxLines, 1);
		ArgumentOutOfRangeException.ThrowIfLessThan(maxCharacters, 1);

		TextLineMap lines = TextLineMap.Build(text);
		int total = lines.LineCount;
		int first = Math.Min(startLine, total);
		int start = first < total ? lines.GetLineStartOffset(first) : text.Length;
		int count = 0;

		while (count < maxLines && first + count < total && EndOf(lines, text, first + count) - start <= maxCharacters)
			count++;

		if (count == 0 && first < total)
		{
			// The first line alone is longer than a page: the page is its start, which does not end inside a surrogate pair.
			int length = maxCharacters > 1 && char.IsHighSurrogate(text[start + maxCharacters - 1]) ? maxCharacters - 1 : maxCharacters;
			int? after = first + 1 < total ? first + 1 : null;

			return new TextPage(text.Substring(start, length), first, 1, total, after, IsCut: true);
		}

		int end = first + count < total ? lines.GetLineStartOffset(first + count) : text.Length;
		int? next = first + count < total ? first + count : null;

		return new TextPage(text[start..end], first, count, total, next, IsCut: false);
	}

	// The offset after a line and its terminator.
	private static int EndOf(TextLineMap lines, string text, int line)
		=> line + 1 < lines.LineCount ? lines.GetLineStartOffset(line + 1) : text.Length;
}
