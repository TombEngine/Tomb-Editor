using System;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// The text of a match row: the line without its leading white space, cut around the match when it is long, and where the match is in it.
/// </summary>
/// <param name="Line">The one-based number of the line.</param>
/// <param name="Text">The text to show.</param>
/// <param name="Start">The offset of the match in <paramref name="Text"/>.</param>
/// <param name="Length">The length of the match in <paramref name="Text"/>; zero when the row marks no part of the text.</param>
internal sealed record ResultMatchText(int Line, string Text, int Start, int Length)
{
	/// <summary>
	/// The most characters a row shows; a longer line is cut around the match.
	/// </summary>
	public const int MaxTextLength = 240;

	private const string Ellipsis = "...";
	private const int LeadingContext = 40;

	/// <summary>
	/// Gets the text before the match.
	/// </summary>
	public string Before => Text[..Start];

	/// <summary>
	/// Gets the text of the match.
	/// </summary>
	public string Match => Text.Substring(Start, Length);

	/// <summary>
	/// Gets the text after the match.
	/// </summary>
	public string After => Text[(Start + Length)..];

	/// <summary>
	/// Makes the text of a row from a line of a file.
	/// </summary>
	/// <param name="line">The one-based number of the line.</param>
	/// <param name="lineText">The text of the line, or a window of it.</param>
	/// <param name="start">The offset of the match in <paramref name="lineText"/>.</param>
	/// <param name="length">The length of the match; a match that spans lines stops at the end of the text.</param>
	/// <returns>The text of the row.</returns>
	public static ResultMatchText Create(int line, string lineText, int start, int length)
	{
		ArgumentNullException.ThrowIfNull(lineText);

		int lead = lineText.Length - lineText.TrimStart().Length;
		string text = lineText.Trim();

		start = Math.Clamp(start - lead, 0, text.Length);
		length = Math.Clamp(length, 0, text.Length - start);

		if (text.Length <= MaxTextLength)
			return new ResultMatchText(line, text, start, length);

		// A long line shows a window around the match, with a mark on each side that was cut.
		int from = Math.Max(0, start - LeadingContext);
		int to = Math.Min(text.Length, from + MaxTextLength);
		string window = text[from..to];
		string prefix = from > 0 ? Ellipsis : string.Empty;
		string suffix = to < text.Length ? Ellipsis : string.Empty;

		return new ResultMatchText(line, prefix + window + suffix, prefix.Length + start - from, Math.Min(length, to - start));
	}
}
