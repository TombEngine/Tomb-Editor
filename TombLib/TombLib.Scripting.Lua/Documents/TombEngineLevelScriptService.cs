using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.Lua.Parsing;

namespace TombLib.Scripting.Lua.Documents;

/// <summary>
/// Resolves Tomb Engine level definitions across the shared flow script and language table.
/// </summary>
public sealed partial class TombEngineLevelScriptService
{
	[GeneratedRegex(@"^\s*(?<key>[A-Za-z_][A-Za-z0-9_]*)\s*=\s*\{\s*""(?<name>(?:\\.|[^""\\])*)""", RegexOptions.Compiled)]
	private static partial Regex GetLanguageEntryRegex();

	[GeneratedRegex(@"^\s*TEN\.Flow\.AddLevel\s*\(\s*(?<key>[A-Za-z_][A-Za-z0-9_]*)\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
	private static partial Regex GetAddLevelRegex();

	private static readonly Regex LanguageEntryRegex = GetLanguageEntryRegex();

	// The backslash and the quote are escaped in the string of a name.
	[GeneratedRegex(@"\\(.)", RegexOptions.Compiled)]
	private static partial Regex GetEscapeRegex();

	private static readonly Regex EscapeRegex = GetEscapeRegex();
	private static readonly Regex AddLevelRegex = GetAddLevelRegex();

	/// <summary>
	/// Determines whether the specified level has both a language entry and a matching flow-script registration.
	/// </summary>
	/// <param name="scriptDocument">The Tomb Engine flow script document.</param>
	/// <param name="languageDocument">The Tomb Engine language strings document.</param>
	/// <param name="levelName">The display name of the level.</param>
	/// <returns><see langword="true"/> when the level is registered in both documents; otherwise, <see langword="false"/>.</returns>
	public bool IsLevelScriptDefined(ITextSnapshot scriptDocument, ITextSnapshot languageDocument, string levelName)
		=> FindLevelLine(scriptDocument, languageDocument, levelName) is not null;

	/// <summary>
	/// Finds the entry of a level in the strings table. The name of an item or of something else can be the same, so it is the first entry with the name whose key the flow script adds as a level.
	/// </summary>
	/// <param name="scriptDocument">The Tomb Engine flow script document.</param>
	/// <param name="languageDocument">The Tomb Engine language strings document.</param>
	/// <param name="levelName">The display name of the level.</param>
	/// <returns>The one-based line of the entry, or <see langword="null"/> when no entry with the name belongs to a level that is added.</returns>
	public int? FindLevelLine(ITextSnapshot scriptDocument, ITextSnapshot languageDocument, string levelName)
	{
		foreach ((string key, int lineNumber) in FindEntries(languageDocument, levelName))
		{
			if (ContainsAddLevelRegistration(scriptDocument, key))
				return lineNumber;
		}

		return null;
	}

	/// <summary>
	/// Finds the key of every entry of the strings table that has a name.
	/// </summary>
	/// <param name="languageDocument">The Tomb Engine language strings document.</param>
	/// <param name="levelName">The display name of the level.</param>
	/// <returns>The keys, in the order of the table.</returns>
	internal static IReadOnlyList<string> FindLevelKeys(ITextSnapshot languageDocument, string levelName)
		=> [.. FindEntries(languageDocument, levelName).Select(static entry => entry.Key)];

	private static List<(string Key, int LineNumber)> FindEntries(ITextSnapshot languageDocument, string levelName)
	{
		var entries = new List<(string Key, int LineNumber)>();

		_ = ScanForMatch(
			languageDocument,
			(line, lineText) =>
			{
				Match match = LanguageEntryRegex.Match(LuaLineParser.StripLineComment(lineText));

				if (match.Success && string.Equals(EscapeRegex.Replace(match.Groups["name"].Value, "$1"), levelName, StringComparison.Ordinal))
					entries.Add((match.Groups["key"].Value, line.LineNumber));

				return false;
			});

		return entries;
	}

	private static bool ContainsAddLevelRegistration(ITextSnapshot scriptDocument, string levelKey)
	{
		return ScanForMatch(
			scriptDocument,
			(_, lineText) =>
			{
				Match match = AddLevelRegex.Match(LuaLineParser.StripLineComment(lineText));

				return match.Success && string.Equals(match.Groups["key"].Value, levelKey, StringComparison.Ordinal);
			});
	}

	private static bool ScanForMatch(ITextSnapshot document, Func<ITextLine, string, bool> lineMatcher)
	{
		LuaLineParserState parserState = default;

		foreach (ITextLine line in document.Lines)
		{
			string lineText = document.GetText(line.Offset, line.Length);
			bool insideLongBlockAtLineStart = parserState.Kind != LuaLineParserStateKind.None;
			LuaLineParser.IsInsideCommentOrString(lineText, parserState, out LuaLineParserState nextState);

			if (!insideLongBlockAtLineStart && lineMatcher(line, lineText))
				return true;

			parserState = nextState;
		}

		return false;
	}
}
