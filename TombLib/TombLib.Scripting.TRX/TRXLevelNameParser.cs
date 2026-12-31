using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TombLib.Scripting.TRX.Resources;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.TRX;

/// <summary>
/// Finds the names of levels in TRX files.
/// </summary>
public static class TRXLevelNameParser
{
	/// <summary>
	/// Matches a TRX title property line. The pattern has no <c>^</c> anchor, so
	/// leading whitespace before the title property is tolerated.
	/// </summary>
	public static readonly Regex LevelPropertyRegex = new(TrxPatterns.LevelProperty, RegexOptions.IgnoreCase);

	private static readonly Regex s_levelCommentRegex = new(@"^\s*//\s*(?:Level\s+)?\d+\s*[:.]\s*(?<name>.+?)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex s_escapeRegex = new(@"\\(?<character>[\\""'])", RegexOptions.CultureInvariant);

	/// <summary>
	/// Finds the <c>title</c> properties whose value is a text, however they are laid out: on a line of their own, with the braces of their object on one line, or several on a line. What is in a comment is left out.
	/// </summary>
	/// <param name="text">The text of a file, or a part of it.</param>
	/// <returns>The name of each title, and where its value is in the text, with its quotes.</returns>
	internal static IEnumerable<(string Name, int Start, int Length)> FindTitles(string text)
	{
		List<TrxToken> tokens = TrxTokenizer.Tokenize(text).FindAll(static token => !token.IsComment);

		for (int i = 0; i + 2 < tokens.Count; i++)
		{
			TrxToken value = tokens[i + 2];

			if (tokens[i].Kind != TrxTokenKind.Punctuation && value.Kind == TrxTokenKind.String && text[tokens[i + 1].Start] == ':'
				&& TrxLevelsLocator.Unquote(text.Substring(tokens[i].Start, tokens[i].Length)).Equals("title", StringComparison.OrdinalIgnoreCase))
			{
				yield return (Unescape(TrxLevelsLocator.Unquote(text.Substring(value.Start, value.Length))), value.Start, value.Length);
			}
		}
	}

	/// <summary>
	/// Gets the text that a string of a file stands for, as far as names have it: with its quotes and backslashes.
	/// </summary>
	/// <param name="value">What is between the quotes of the string.</param>
	/// <returns>The text.</returns>
	internal static string Unescape(string value)
		=> s_escapeRegex.Replace(value, "${character}");

	/// <summary>
	/// Extracts the level name from a title property line, e.g. <c>"title": "MyLevel",</c>
	/// returns <c>MyLevel</c>.
	/// </summary>
	public static string ExtractTitleName(string lineText)
		=> LevelPropertyRegex.Replace(lineText, string.Empty).Trim().TrimEnd(',').Trim('"');

	/// <summary>
	/// Reads the level name from a comment line that names the level below it, as the templates of the engine have them, e.g. <c>// Level 3: Caves</c> or <c>// 3. Caves</c>.
	/// </summary>
	/// <param name="lineText">The text of the line, without its terminator.</param>
	/// <returns>The name, or <see langword="null"/> when the line is no such comment.</returns>
	public static string? ReadLevelComment(string lineText)
		=> s_levelCommentRegex.Match(lineText) is { Success: true } match ? match.Groups["name"].Value : null;
}
