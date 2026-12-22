using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Lua.Parsing;

namespace TombLib.Scripting.Lua.Documents;

/// <summary>
/// Takes a level out of the Tomb Engine scripts: the statements that define and add it in the flow script, and its entry in the strings table. The service reads snapshots of the documents and returns
/// the edits; the host applies them in one undo step.
/// </summary>
/// <remarks>
/// <para>
/// A flow script is a program, so only statements that name the level by its variable at their start are the level's: <c>name = TEN.Flow.Level()</c>, <c>name.property = ...</c> and
/// <c>TEN.Flow.AddLevel(name)</c>, each with the lines that its brackets span. When any other code uses the variable, or a statement does not end with its line, nothing is removed: the rest of the
/// script would fail when it runs.
/// </para>
/// </remarks>
public sealed class TombEngineLevelRemovalService
{
	private static readonly Regex s_secondRegex = new(@"[;,]\s*\S|=(?!=).*(?<![=~<>])=(?!=)|\b(?:function|if|for|while|do|then|end)\b");

	/// <summary>
	/// Creates the edits that remove a level.
	/// </summary>
	/// <param name="scriptDocument">The Tomb Engine flow script document, or <see langword="null"/> when the project has none.</param>
	/// <param name="languageDocument">The Tomb Engine language strings document.</param>
	/// <param name="levelName">The display name of the level.</param>
	/// <returns>The edits of the two documents, or the reason why the level cannot be removed.</returns>
	public LevelRemoval CreateRemoval(ITextSnapshot? scriptDocument, ITextSnapshot languageDocument, string levelName)
	{
		IReadOnlyList<string> keys = TombEngineLevelScriptService.FindLevelKeys(languageDocument, levelName);

		if (keys.Count != 1)
			return LevelRemoval.Refused(keys.Count == 0 ? "No entry of the strings table has the name." : "Several entries of the strings table have the name.");

		string key = keys[0];
		List<CodeLine> lines = scriptDocument is null ? [] : ReadLines(scriptDocument);

		if (FindStatements(lines, key, out string failure) is not { } owned)
			return LevelRemoval.Refused(failure);

		// The strings of the engine are in the same table: without a statement of the level, nothing tells that the entry is not one of them.
		if (scriptDocument is null || !owned.Contains(true))
			return LevelRemoval.Refused("The flow script has no statement of the level.");

		IReadOnlyList<TextEdit> scriptEdits = DeleteStatements(scriptDocument, lines, owned, key);

		// The key in quotes is what looks the string up; another level may use it for its own title.
		if (lines.Where((_, index) => !owned[index]).Any(line => line.Text.Contains("\"" + key + "\"", StringComparison.Ordinal)))
			return new LevelRemoval(scriptEdits, [], null);

		return RemoveEntry(languageDocument, key) is { } entry
			? new LevelRemoval(scriptEdits, [entry], null)
			: LevelRemoval.Refused("The entry of the strings table shares its lines with other code.");
	}

	// Which lines are statements of the level, or null when other code uses it.
	private static bool[]? FindStatements(List<CodeLine> lines, string key, out string failure)
	{
		string name = Regex.Escape(key);
		var ownRegex = new Regex($@"^\s*(?:(?:local\s+)?{name}\s*=(?!=)|{name}\s*(?:\.\s*\w+|\[[^\]]*\])+\s*=(?!=)|(?:TEN\s*\.\s*)?(?:Flow\s*\.\s*)?AddLevel\s*\(\s*{name}\s*\))");
		var useRegex = new Regex($@"(?<![\w.]){name}(?!\w)");
		var owned = new bool[lines.Count];

		failure = string.Empty;

		for (int i = 0; i < lines.Count; i++)
		{
			CodeLine line = lines[i];

			if (line.DepthBefore == 0 && !line.StartsInsideText && ownRegex.IsMatch(line.Code))
			{
				if (FindEnd(lines, i) is not { } end || HasSecondStatement(lines, i, end))
				{
					failure = $"A statement of the level at line {i + 1} of the flow script shares its lines with other code.";

					return null;
				}

				Array.Fill(owned, true, i, end - i + 1);
				i = end;
			}
			else if (useRegex.IsMatch(line.Code))
			{
				failure = $"Other code of the flow script uses the level at line {i + 1}.";

				return null;
			}
		}

		return owned;
	}

	private static List<TextEdit> DeleteStatements(ITextSnapshot document, List<CodeLine> lines, bool[] owned, string key)
	{
		int first = Array.IndexOf(owned, true);
		int last = Array.LastIndexOf(owned, true);

		// The comment that names the level, as the generated definition has it, goes with the first statement.
		int comment = first - 1;

		while (comment >= 0 && lines[comment].IsBlank)
			comment--;

		if (comment >= 0 && string.Equals(lines[comment].Text.Trim(), $"-- {key} level", StringComparison.OrdinalIgnoreCase))
			first = comment;

		// Blank lines and comments between the statements are part of the definition; with other code between them, only the statements go.
		if (Enumerable.Range(first, last - first + 1).All(index => owned[index] || lines[index].HasNoCode))
			return [SnapshotEdits.DeleteBlock(document, first + 1, last + 1)];

		var edits = new List<TextEdit>();

		for (int i = 0; i < lines.Count; i++)
		{
			if (!owned[i])
				continue;

			int end = i;

			while (end + 1 < lines.Count && owned[end + 1])
				end++;

			edits.Add(SnapshotEdits.DeleteLines(document, i + 1, end + 1));
			i = end;
		}

		return edits;
	}

	private static TextEdit? RemoveEntry(ITextSnapshot document, string key)
	{
		List<CodeLine> lines = ReadLines(document);
		var entryRegex = new Regex($@"^\s*{Regex.Escape(key)}\s*=\s*\{{");
		int index = lines.FindIndex(line => !line.StartsInsideText && entryRegex.IsMatch(line.Code));

		if (index < 0 || FindEnd(lines, index) is not { } end)
			return null;

		// The entry ends its line, with or without its comma; anything after that is another entry.
		string last = lines[end].Code.TrimEnd().TrimEnd(',', ';').TrimEnd();

		return last.EndsWith('}') && !HasSecondStatement(lines, index, end) ? SnapshotEdits.DeleteLines(document, index + 1, end + 1) : null;
	}

	// The line where the brackets that a statement opens are closed again and its value is there, or null when a line closes more than the statement opened.
	private static int? FindEnd(List<CodeLine> lines, int start)
	{
		int depth = lines[start].DepthBefore;

		for (int i = start; i < lines.Count; i++)
		{
			CodeLine line = lines[i];

			if (line.LowestDepth < depth)
				return null;

			if (line.DepthAfter == depth && !line.EndsInsideText && !line.EndsOpen)
				return i;
		}

		return null;
	}

	// Whether a line of a statement has another statement or entry on it: code after a semicolon or a comma at the depth of the statement, or a second assignment. A function or another block does not end with
	// the brackets of its line, so it counts as one too.
	private static bool HasSecondStatement(List<CodeLine> lines, int start, int end)
	{
		string code = string.Join(' ', lines.Skip(start).Take(end - start + 1).Select(line => line.CodeAtDepth(lines[start].DepthBefore)));

		return s_secondRegex.IsMatch(code.TrimEnd().TrimEnd(',', ';'));
	}

	private static List<CodeLine> ReadLines(ITextSnapshot document)
	{
		var lines = new List<CodeLine>(document.LineCount);
		LuaLineParserState state = default;
		int depth = 0;

		foreach (ITextLine line in document.Lines)
		{
			string text = document.GetText(line.Offset, line.Length);
			LuaLineParserState next = state;
			int before = depth;
			int lowest = depth;
			var code = new StringBuilder(text.Length);
			var depths = new List<int>(text.Length);

			// Comments and the text of strings are left out of the code.
			foreach (char character in LuaLineParser.EnumerateStructuralCharacters(text, state, final => next = final))
			{
				if (character is '}' or ')' or ']')
					lowest = Math.Min(lowest, --depth);

				_ = code.Append(character);
				depths.Add(depth);

				if (character is '{' or '(' or '[')
					depth++;
			}

			lines.Add(new CodeLine(text, state.Kind != LuaLineParserStateKind.None, next.Kind != LuaLineParserStateKind.None, before, depth, lowest, code.ToString(), depths));
			state = next;
		}

		return lines;
	}

	// A line of a document with what the brackets and the long strings of the lines above it mean for it.
	private sealed record CodeLine(string Text, bool StartsInsideText, bool EndsInsideText, int DepthBefore, int DepthAfter, int LowestDepth, string Code, IReadOnlyList<int> Depths)
	{
		public bool IsBlank => string.IsNullOrWhiteSpace(Text);

		public bool HasNoCode => !StartsInsideText && !EndsInsideText && string.IsNullOrWhiteSpace(LuaLineParser.StripLineComment(Text));

		// The value of the statement comes on the next line. A string is not in the code, so what is before a comment is looked at.
		public bool EndsOpen
		{
			get
			{
				string end = (StartsInsideText ? Code : LuaLineParser.StripLineComment(Text)).TrimEnd();

				return end.Length == 0 ? !StartsInsideText : end.EndsWith("..", StringComparison.Ordinal) || end[^1] is '=' or '+' or '-' or '*' or '/';
			}
		}

		// The code outside of the brackets that the statement opened, the brackets included.
		public string CodeAtDepth(int depth)
			=> string.Concat(Code.Where((_, index) => Depths[index] == depth));
	}
}

/// <summary>
/// The edits that take a level out of the Tomb Engine scripts.
/// </summary>
/// <param name="ScriptEdits">The edits of the flow script; empty when it does not have the level.</param>
/// <param name="LanguageEdits">The edits of the strings table; empty when the string is still used.</param>
/// <param name="Failure">Why nothing can be removed, or <see langword="null"/>.</param>
public sealed record LevelRemoval(IReadOnlyList<TextEdit> ScriptEdits, IReadOnlyList<TextEdit> LanguageEdits, string? Failure)
{
	/// <summary>
	/// Creates the answer for a level that stays.
	/// </summary>
	/// <param name="failure">The reason.</param>
	/// <returns>The answer, without edits.</returns>
	public static LevelRemoval Refused(string failure)
		=> new([], [], failure);
}
