using System;
using System.Collections.Generic;

namespace TombLib.Scripting.TRX.Services;

/// <summary>
/// The kinds of token of a JSON5 text that the tolerant scanner tells apart.
/// </summary>
internal enum TrxTokenKind
{
	/// <summary>One of <c>{ } [ ] : ,</c>.</summary>
	Punctuation,

	/// <summary>A string in double or single quotes; one that is not closed ends at the end of its line.</summary>
	String,

	/// <summary>Anything else that is not white space: a number, <c>true</c>, a bare key.</summary>
	Word,

	/// <summary>A <c>//</c> comment up to the end of its line.</summary>
	LineComment,

	/// <summary>A <c>/* */</c> comment; one that is not closed runs to the end of the text.</summary>
	BlockComment
}

/// <summary>
/// One token of a JSON5 text.
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="Start">The offset of its first character.</param>
/// <param name="Length">The number of characters.</param>
internal readonly record struct TrxToken(TrxTokenKind Kind, int Start, int Length)
{
	/// <summary>
	/// Gets the offset after the token.
	/// </summary>
	public int End => Start + Length;

	/// <summary>
	/// Gets a value indicating whether the token is a comment.
	/// </summary>
	public bool IsComment => Kind is TrxTokenKind.LineComment or TrxTokenKind.BlockComment;
}

/// <summary>
/// A tolerant scanner of a JSON5 text (plan phase 6, TRX): it never fails, so a document that is being typed still has tokens, and it knows what the JSON5 files of
/// TRX use (comments, single quoted strings, bare keys, trailing commas).
/// </summary>
internal static class TrxTokenizer
{
	/// <summary>
	/// Splits a text into tokens; white space is skipped.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The tokens in order.</returns>
	public static List<TrxToken> Tokenize(string text)
	{
		var tokens = new List<TrxToken>();
		int i = 0;

		while (i < text.Length)
		{
			char c = text[i];

			if (char.IsWhiteSpace(c))
			{
				i++;
			}
			else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
			{
				int end = LineEnd(text, i);

				tokens.Add(new TrxToken(TrxTokenKind.LineComment, i, end - i));
				i = end;
			}
			else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
			{
				int close = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
				int end = close < 0 ? text.Length : close + 2;

				tokens.Add(new TrxToken(TrxTokenKind.BlockComment, i, end - i));
				i = end;
			}
			else if (c is '{' or '}' or '[' or ']' or ':' or ',')
			{
				tokens.Add(new TrxToken(TrxTokenKind.Punctuation, i, 1));
				i++;
			}
			else if (c is '"' or '\'')
			{
				int end = StringEnd(text, i, c);

				tokens.Add(new TrxToken(TrxTokenKind.String, i, end - i));
				i = end;
			}
			else
			{
				int start = i;

				while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not ('{' or '}' or '[' or ']' or ':' or ',' or '"' or '\'') && !StartsComment(text, i))
					i++;

				tokens.Add(new TrxToken(TrxTokenKind.Word, start, i - start));
			}
		}

		return tokens;
	}

	private static bool StartsComment(string text, int index)
		=> text[index] == '/' && index + 1 < text.Length && text[index + 1] is '/' or '*';

	private static int LineEnd(string text, int from)
	{
		int end = text.AsSpan(from).IndexOfAny('\r', '\n');

		return end < 0 ? text.Length : from + end;
	}

	// The closing quote, or the end of the line for a string that is not closed.
	private static int StringEnd(string text, int start, char quote)
	{
		int i = start + 1;

		while (i < text.Length && text[i] is not ('\r' or '\n'))
		{
			if (text[i] == '\\')
				i += 2;
			else if (text[i] == quote)
				return i + 1;
			else
				i++;
		}

		return Math.Min(i, text.Length);
	}
}
