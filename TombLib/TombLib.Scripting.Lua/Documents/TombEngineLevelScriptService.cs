using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Lua.Parsing;

namespace TombLib.Scripting.Lua.Documents;

/// <summary>
/// Finds and renames Tomb Engine levels across the shared flow script and language table.
/// </summary>
public sealed partial class TombEngineLevelScriptService
{
	[GeneratedRegex(@"^\s*(?<key>[A-Za-z_][A-Za-z0-9_]*)\s*=\s*\{\s*""(?<name>(?:\\.|[^""\\])*)""", RegexOptions.Compiled)]
	private static partial Regex GetLanguageEntryRegex();

	[GeneratedRegex(@"^\s*(?:(?:TEN\s*\.\s*)?Flow\s*\.\s*)?AddLevel\s*\(\s*(?<key>[A-Za-z_][A-Za-z0-9_]*)\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
	private static partial Regex GetAddLevelRegex();

	// An entry whose name is on one of the next lines.
	[GeneratedRegex(@"^\s*[A-Za-z_][A-Za-z0-9_]*\s*=\s*(?:\{\s*)?$", RegexOptions.Compiled)]
	private static partial Regex GetOpenEntryRegex();

	[GeneratedRegex(@"^\s*(?<variable>[A-Za-z_][A-Za-z0-9_]*)\s*\.\s*nameKey\s*=\s*(?<quote>[""'])(?<key>[^""'\\]*)\k<quote>", RegexOptions.Compiled)]
	private static partial Regex GetNameKeyRegex();

	private static readonly Regex LanguageEntryRegex = GetLanguageEntryRegex();
	private static readonly Regex OpenEntryRegex = GetOpenEntryRegex();
	private static readonly Regex NameKeyRegex = GetNameKeyRegex();

	// The backslash and the quote are escaped in the string of a name.
	[GeneratedRegex(@"\\(.)", RegexOptions.Compiled)]
	private static partial Regex GetEscapeRegex();

	private static readonly Regex EscapeRegex = GetEscapeRegex();
	private static readonly Regex AddLevelRegex = GetAddLevelRegex();

	/// <summary>
	/// Determines whether the flow script adds a level with a name.
	/// </summary>
	/// <param name="scriptDocument">The Tomb Engine flow script document.</param>
	/// <param name="languageDocument">The Tomb Engine language strings document.</param>
	/// <param name="levelName">The display name of the level.</param>
	/// <returns><see langword="true"/> when at least one level of the flow script has the name in the strings table; otherwise, <see langword="false"/>.</returns>
	public bool IsLevelScriptDefined(ITextSnapshot scriptDocument, ITextSnapshot languageDocument, string levelName)
		=> FindLevels(scriptDocument, languageDocument, levelName).Count > 0;

	/// <summary>
	/// Creates the edit that gives a level another name in the strings table.
	/// </summary>
	/// <param name="scriptDocument">The Tomb Engine flow script document, or <see langword="null"/> when the project has none.</param>
	/// <param name="languageDocument">The Tomb Engine language strings document.</param>
	/// <param name="oldName">The display name of the level.</param>
	/// <param name="newName">The new name.</param>
	/// <returns>The edit, or <see langword="null"/> when no level has the name, or several have it.</returns>
	public TextEdit? RenameLevel(ITextSnapshot? scriptDocument, ITextSnapshot languageDocument, string oldName, string newName)
	{
		if (FindLevels(scriptDocument, languageDocument, oldName) is not [LevelEntry level])
			return null;

		var range = new TextPositionRange(SnapshotEdits.GetPosition(languageDocument, level.NameStart), SnapshotEdits.GetPosition(languageDocument, level.NameStart + level.NameLength));

		return new TextEdit(range, newName.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal));
	}

	/// <summary>
	/// Finds the levels with a name. The strings table has the names of items and of other things too, so an entry counts only when the flow script adds a level with its key: the <c>nameKey</c> of the level, or its
	/// variable when it has none. Reading, renaming and removing all ask here; with several levels of one name the level is there, but nothing tells which one is meant, so none of them is changed.
	/// </summary>
	/// <param name="scriptDocument">The Tomb Engine flow script document, or <see langword="null"/> when the project has none.</param>
	/// <param name="languageDocument">The Tomb Engine language strings document.</param>
	/// <param name="levelName">The display name of the level.</param>
	/// <returns>The levels, in the order of the strings table.</returns>
	internal static IReadOnlyList<LevelEntry> FindLevels(ITextSnapshot? scriptDocument, ITextSnapshot languageDocument, string levelName)
	{
		if (scriptDocument is null)
			return [];

		var added = new HashSet<string>(StringComparer.Ordinal);
		var nameKeys = new Dictionary<string, string>(StringComparer.Ordinal);

		foreach ((_, string code) in ReadCodeLines(scriptDocument))
		{
			if (AddLevelRegex.Match(code) is { Success: true } add)
				_ = added.Add(add.Groups["key"].Value);
			else if (NameKeyRegex.Match(code) is { Success: true } assignment)
				nameKeys[assignment.Groups["variable"].Value] = assignment.Groups["key"].Value;
		}

		ILookup<string, string> variables = added.ToLookup(variable => nameKeys.GetValueOrDefault(variable, variable), StringComparer.Ordinal);
		var levels = new List<LevelEntry>();
		string open = string.Empty;

		foreach ((int start, string line) in ReadCodeLines(languageDocument))
		{
			string code = open + line;
			Match entry = LanguageEntryRegex.Match(code);
			Group name = entry.Groups["name"];

			if (entry.Success && string.Equals(EscapeRegex.Replace(name.Value, "$1"), levelName, StringComparison.Ordinal))
				levels.AddRange(variables[entry.Groups["key"].Value].Select(variable => new LevelEntry(variable, entry.Groups["key"].Value, start + name.Index - open.Length, name.Length)));

			open = OpenEntryRegex.IsMatch(code) ? code : string.Empty;
		}

		return levels;
	}

	// The lines that do not start in a long comment or string, without their comments.
	private static IEnumerable<(int Start, string Code)> ReadCodeLines(ITextSnapshot document)
	{
		LuaLineParserState parserState = default;

		foreach (ITextLine line in document.Lines)
		{
			string lineText = document.GetText(line.Offset, line.Length);
			bool insideLongBlockAtLineStart = parserState.Kind != LuaLineParserStateKind.None;
			LuaLineParser.IsInsideCommentOrString(lineText, parserState, out parserState);

			if (!insideLongBlockAtLineStart)
				yield return (line.Offset, LuaLineParser.StripLineComment(lineText));
		}
	}

	/// <summary>
	/// A level of the flow script that has its name in the strings table.
	/// </summary>
	/// <param name="Variable">The variable of the level in the flow script.</param>
	/// <param name="Key">The key of the name in the strings table.</param>
	/// <param name="NameStart">Where the name is in the strings document, without its quotes.</param>
	/// <param name="NameLength">The length of the name as it is written there.</param>
	internal readonly record struct LevelEntry(string Variable, string Key, int NameStart, int NameLength);
}
