using System;
using System.Collections.Generic;

namespace TombLib.Scripting.TRX.Services;

/// <summary>
/// One level object of the <c>levels</c> array of a TRX game flow file.
/// </summary>
/// <param name="Start">The offset of its <c>{</c>.</param>
/// <param name="End">The offset after its <c>}</c>.</param>
/// <param name="CommaEnd">The offset after the comma that follows it, or <see langword="null"/> when none does.</param>
internal sealed record TrxLevelElement(int Start, int End, int? CommaEnd);

/// <summary>
/// The <c>levels</c> array of a TRX game flow file.
/// </summary>
/// <param name="ArrayStart">The offset of its <c>[</c>.</param>
/// <param name="ArrayEnd">The offset of its <c>]</c>.</param>
/// <param name="Elements">The level objects in order.</param>
/// <param name="Engine">The number of the <c>engine</c> property of the file, or <see langword="null"/> when it has none.</param>
internal sealed record TrxLevelsInfo(int ArrayStart, int ArrayEnd, IReadOnlyList<TrxLevelElement> Elements, int? Engine);

/// <summary>
/// Finds the <c>levels</c> array of a TRX game flow file with the tolerant scanner (plan phase 6, TRX), never with a JSON parser, so a file with comments, single
/// quotes, bare keys or a trailing comma is read as it is written.
/// </summary>
/// <remarks>
/// <para>
/// The answer is unambiguous or none: the file must be one object, hold the key <c>levels</c> once at its top level, whose value is an array that closes and
/// holds objects only. Anything else is a failure with its reason, and the caller changes nothing.
/// </para>
/// </remarks>
internal static class TrxLevelsLocator
{
	/// <summary>
	/// Finds the <c>levels</c> array.
	/// </summary>
	/// <param name="text">The text of the file.</param>
	/// <param name="info">The array, when the call succeeds.</param>
	/// <param name="failure">The reason, when it does not.</param>
	/// <returns><see langword="true"/> when the array was found unambiguously.</returns>
	public static bool TryFind(string text, out TrxLevelsInfo info, out string failure)
	{
		info = new TrxLevelsInfo(0, 0, [], null);

		List<TrxToken> tokens = Code(TrxTokenizer.Tokenize(text));

		if (tokens.Count == 0 || !IsPunctuation(text, tokens[0], '{'))
		{
			failure = "The file is not one object.";

			return false;
		}

		int depth = 0;
		int? arrayToken = null;
		int? engine = null;
		var candidates = 0;

		for (int i = 0; i < tokens.Count; i++)
		{
			TrxToken token = tokens[i];

			if (token.Kind == TrxTokenKind.Punctuation)
			{
				char c = text[token.Start];

				if (c is '{' or '[')
					depth++;
				else if (c is '}' or ']')
					depth--;

				continue;
			}

			// A key of the top-level object: a string or a bare word, then a colon.
			if (depth != 1 || i + 1 >= tokens.Count || !IsPunctuation(text, tokens[i + 1], ':'))
				continue;

			string key = Unquote(text.Substring(token.Start, token.Length));

			if (key == "levels")
			{
				candidates++;
				arrayToken = i + 2;
			}
			else if (key == "engine" && i + 2 < tokens.Count && int.TryParse(text.AsSpan(tokens[i + 2].Start, tokens[i + 2].Length), out int number))
			{
				engine = number;
			}
		}

		if (candidates != 1 || arrayToken is not { } open || open >= tokens.Count || !IsPunctuation(text, tokens[open], '['))
		{
			failure = candidates == 0 ? "The file has no levels array." : candidates > 1 ? "The file has several levels keys." : "The value of levels is not an array.";

			return false;
		}

		return TryReadArray(text, tokens, open, engine, out info, out failure);
	}

	private static bool TryReadArray(string text, List<TrxToken> tokens, int open, int? engine, out TrxLevelsInfo info, out string failure)
	{
		var elements = new List<TrxLevelElement>();
		int i = open + 1;

		info = new TrxLevelsInfo(0, 0, [], engine);

		while (i < tokens.Count)
		{
			TrxToken token = tokens[i];

			if (IsPunctuation(text, token, ']'))
			{
				info = new TrxLevelsInfo(tokens[open].Start, token.Start, elements, engine);
				failure = string.Empty;

				return true;
			}

			if (IsPunctuation(text, token, ','))
			{
				i++;

				continue;
			}

			if (!IsPunctuation(text, token, '{'))
			{
				failure = "The levels array holds something that is not an object.";

				return false;
			}

			int end = FindClose(text, tokens, i);

			if (end < 0)
			{
				failure = "A level object is not closed.";

				return false;
			}

			int? commaEnd = end + 1 < tokens.Count && IsPunctuation(text, tokens[end + 1], ',') ? tokens[end + 1].End : null;

			elements.Add(new TrxLevelElement(token.Start, tokens[end].End, commaEnd));
			i = end + 1;
		}

		failure = "The levels array is not closed.";

		return false;
	}

	// The index of the token that closes the object or array that starts at the token, or -1.
	private static int FindClose(string text, List<TrxToken> tokens, int start)
	{
		int depth = 0;

		for (int i = start; i < tokens.Count; i++)
		{
			if (tokens[i].Kind != TrxTokenKind.Punctuation)
				continue;

			char c = text[tokens[i].Start];

			if (c is '{' or '[')
				depth++;
			else if (c is '}' or ']' && --depth == 0)
				return i;
		}

		return -1;
	}

	private static List<TrxToken> Code(List<TrxToken> tokens)
		=> tokens.FindAll(static token => !token.IsComment);

	private static bool IsPunctuation(string text, TrxToken token, char c)
		=> token.Kind == TrxTokenKind.Punctuation && text[token.Start] == c;

	/// <summary>
	/// Gets the text of a key or string without its quotes.
	/// </summary>
	/// <param name="token">The text of the token.</param>
	/// <returns>The text without the quotes.</returns>
	public static string Unquote(string token)
		=> token.Length >= 2 && token[0] is '"' or '\'' && token[^1] == token[0] ? token[1..^1] : token;
}
