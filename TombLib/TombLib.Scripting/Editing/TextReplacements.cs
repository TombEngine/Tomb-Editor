using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;

namespace TombLib.Scripting.Editing;

/// <summary>
/// One replacement of a text in a document, found by its content and not by an offset.
/// </summary>
/// <param name="OldText">The text to find; it must occur exactly once at the time the replacement applies.</param>
/// <param name="NewText">The text that takes its place; empty deletes the old text.</param>
public sealed record TextReplacement(string OldText, string NewText);

/// <summary>
/// Why a list of replacements could not be applied to a text.
/// </summary>
public enum TextReplacementFailure
{
	/// <summary>Every replacement applied.</summary>
	None,

	/// <summary>A replacement has an empty old text, which would land anywhere.</summary>
	EmptyOldText,

	/// <summary>The old text of a replacement does not occur in the text.</summary>
	NotFound,

	/// <summary>The old text of a replacement occurs more than once in the text.</summary>
	Ambiguous
}

/// <summary>
/// The outcome of <see cref="TextReplacements.Apply"/>: the new text, or the replacement that failed and why.
/// </summary>
/// <param name="Text">The text with every replacement applied, or <see langword="null"/> when one failed.</param>
/// <param name="Failure">Why a replacement failed, or <see cref="TextReplacementFailure.None"/>.</param>
/// <param name="FailedIndex">The index of the replacement that failed, or <c>-1</c>.</param>
public sealed record TextReplacementResult(string? Text, TextReplacementFailure Failure, int FailedIndex)
{
	/// <summary>Gets a value indicating whether every replacement applied.</summary>
	public bool Succeeded => Failure == TextReplacementFailure.None;
}

/// <summary>
/// Applies replacements to a text, each finding the text it replaces by content, so a caller that read the text a moment ago does not need offsets that a later edit
/// would move. All or nothing: one replacement that cannot be placed fails the whole list.
/// </summary>
/// <remarks>
/// The rule is the one of a proposed change of the editor commands (<c>editor.proposeChange</c>), so an agent that writes a change for one of the two commands can send it to the
/// other: each replacement applies to the result of the ones before it, and text with CRLF line terminators is edited as LF text and goes back to CRLF, while text with LF
/// terminators or none takes the old and new text as LF text, so a replacement matches whichever terminators the caller wrote. Text with mixed terminators is edited as it is.
/// </remarks>
public static class TextReplacements
{
	/// <summary>
	/// Applies the replacements in order.
	/// </summary>
	/// <param name="text">The text now.</param>
	/// <param name="replacements">The replacements, in the order they apply.</param>
	/// <returns>The new text, with the line terminators of <paramref name="text"/>, or the replacement that failed.</returns>
	public static TextReplacementResult Apply(string text, IReadOnlyList<TextReplacement> replacements)
	{
		LineTerminatorStyle style = LineTerminatorDetector.Detect(text);

		bool isCrLf = style == LineTerminatorStyle.CrLf;
		bool normalizes = isCrLf || style is LineTerminatorStyle.Lf or LineTerminatorStyle.None;

		string current = isCrLf ? LineTerminatorNormalizer.NormalizeToLineFeeds(text) : text;

		for (int index = 0; index < replacements.Count; index++)
		{
			TextReplacement replacement = replacements[index];

			string oldText = normalizes ? LineTerminatorNormalizer.NormalizeToLineFeeds(replacement.OldText) : replacement.OldText;
			string newText = normalizes ? LineTerminatorNormalizer.NormalizeToLineFeeds(replacement.NewText) : replacement.NewText;

			if (oldText.Length == 0)
				return new TextReplacementResult(null, TextReplacementFailure.EmptyOldText, index);

			int offset = current.IndexOf(oldText, StringComparison.Ordinal);

			if (offset < 0)
				return new TextReplacementResult(null, TextReplacementFailure.NotFound, index);

			if (current.IndexOf(oldText, offset + 1, StringComparison.Ordinal) >= 0)
				return new TextReplacementResult(null, TextReplacementFailure.Ambiguous, index);

			current = string.Concat(current.AsSpan(0, offset), newText, current.AsSpan(offset + oldText.Length));
		}

		return new TextReplacementResult(isCrLf ? current.Replace("\n", "\r\n", StringComparison.Ordinal) : current, TextReplacementFailure.None, -1);
	}

	/// <summary>
	/// Writes a whole new text with the line terminators of the text it replaces, by the rule of <see cref="Apply"/>: CRLF text takes the new text as CRLF, LF text or text
	/// without a terminator takes it as LF, and text with mixed terminators takes it as it is.
	/// </summary>
	/// <param name="text">The text now.</param>
	/// <param name="newText">The text that replaces it.</param>
	/// <returns>The new text with the terminators of <paramref name="text"/>.</returns>
	public static string WithLineTerminatorsOf(string text, string newText)
	{
		LineTerminatorStyle style = LineTerminatorDetector.Detect(text);

		return style switch
		{
			LineTerminatorStyle.CrLf => LineTerminatorNormalizer.NormalizeToLineFeeds(newText).Replace("\n", "\r\n", StringComparison.Ordinal),
			LineTerminatorStyle.Lf or LineTerminatorStyle.None => LineTerminatorNormalizer.NormalizeToLineFeeds(newText),
			_ => newText
		};
	}
}
