using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Game;

/// <summary>
/// Works out the edits that change the name of a picture in a script (plan step 8.2b, decision Q4): a name that is there is replaced inside its quotes; a name that is not there is
/// added where the script keeps such names; a name is removed again to undo an addition. Everything else in the script, its comments and layout included, is left as it is. The editor
/// works on text and has no file, so the Scripting Studio can apply the same edits to a document that is open and has changes that are not saved.
/// </summary>
public static class ScriptReferenceEditor
{
	/// <summary>
	/// Works out the edits that change the name of a picture.
	/// </summary>
	/// <param name="text">The text of the script as it is now.</param>
	/// <param name="locator">Where the script names the picture.</param>
	/// <param name="oldValue">The name that the script has to name now, or <see langword="null"/> when it has to name none (the name is added).</param>
	/// <param name="newValue">The new name, or <see langword="null"/> to remove the name (undoing an addition).</param>
	/// <returns>
	/// The edits; an empty list when the script says what it should already. <see langword="null"/> when the change cannot be made: the script names another picture than
	/// <paramref name="oldValue"/> (it was changed meanwhile), or it has no place where the name can be added.
	/// </returns>
	public static IReadOnlyList<ScriptTextEdit>? Compute(string text, ScriptReferenceLocator locator, string? oldValue, string? newValue)
	{
		ScriptReference? current = ScriptReferenceReader.Find(text, locator);

		if (newValue is null)
			return Remove(text, locator, current, oldValue);

		if (current is not null)
		{
			if (string.Equals(current.Value, newValue, StringComparison.Ordinal))
				return [];

			if (oldValue is null || !string.Equals(current.Value, oldValue, StringComparison.Ordinal))
				return null;

			return [new ScriptTextEdit(current.Start, current.Length, Escape(newValue, current.Quote))];
		}

		// The script names no picture. A name that it should have named is a change that was made meanwhile.
		return oldValue is null ? Insert(text, locator, newValue) : null;
	}

	/// <summary>
	/// Finds where the caret goes to show the picture of a slot in its script: at the name when the script names the picture, otherwise where the name would be added.
	/// </summary>
	/// <param name="text">The text of the script as it is now.</param>
	/// <param name="locator">Where the script names the picture.</param>
	/// <returns>The position in the text; <see langword="null"/> when the script names no picture and has no place where the name can be added.</returns>
	public static int? Locate(string text, ScriptReferenceLocator locator)
	{
		if (ScriptReferenceReader.Find(text, locator) is { } current)
			return current.Start;

		return Insert(text, locator, "x") is { Count: > 0 } edits ? edits[0].Offset : null;
	}

	/// <summary>
	/// Applies edits to a text.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="edits">The edits, which do not overlap.</param>
	/// <returns>The new text.</returns>
	public static string Apply(string text, IEnumerable<ScriptTextEdit> edits)
	{
		var builder = new StringBuilder(text);

		foreach (ScriptTextEdit edit in edits.OrderByDescending(static edit => edit.Offset))
			builder.Remove(edit.Offset, edit.Length).Insert(edit.Offset, edit.Text);

		return builder.ToString();
	}

	private static string Escape(string value, char quote)
		=> Json5Scanner.Escape(value, quote);

	private static IReadOnlyList<ScriptTextEdit>? Remove(string text, ScriptReferenceLocator locator, ScriptReference? current, string? oldValue)
	{
		if (current is null)
			return [];

		if (oldValue is not null && !string.Equals(current.Value, oldValue, StringComparison.Ordinal))
			return null;

		(int start, int end)? line = locator switch
		{
			GameflowJsonPathLocator json => FindJsonMemberSpan(text, json.JsonPath),
			_ => FindStatementLine(text, current)
		};

		return line is { } span ? [new ScriptTextEdit(span.start, span.end - span.start, string.Empty)] : null;
	}

	private static IReadOnlyList<ScriptTextEdit>? Insert(string text, ScriptReferenceLocator locator, string value)
		=> locator switch
		{
			GameflowJsonPathLocator json => InsertJson(text, json.JsonPath, value),
			LuaCallLocator call => InsertLuaCall(text, call.Function, value),
			LuaLevelPropertyLocator property => InsertLuaProperty(text, property, value),
			_ => null
		};

	// A property of the root object is added as the first one, with the indentation of the one that is the first now.
	private static IReadOnlyList<ScriptTextEdit>? InsertJson(string text, string path, string value)
	{
		if (ScriptReferenceReader.SplitPath(path).Count() != 1 || path.Contains('[', StringComparison.Ordinal) || Json5Scanner.Parse(text) is not { Kind: Json5Kind.Object } root)
			return null;

		string newLine = NewLineOf(text);
		string indent = root.Members.Count > 0 ? IndentOf(text, root.Members[0].Start) : "    ";
		string member = indent + "\"" + path + "\": \"" + Escape(value, '"') + "\"";

		return root.Members.Count > 0
			? [new ScriptTextEdit(root.Start + 1, 0, newLine + member + ",")]
			: [new ScriptTextEdit(root.Start + 1, 0, newLine + member + newLine)];
	}

	private static (int, int)? FindJsonMemberSpan(string text, string path)
	{
		if (ScriptReferenceReader.SplitPath(path).Count() != 1 || Json5Scanner.Parse(text) is not { Kind: Json5Kind.Object } root || root.Find(path) is not { } member)
			return null;

		int lineStart = LineStart(text, member.Start);
		int lineEnd = LineEnd(text, member.End);

		// The member is alone on its lines: the lines go. Otherwise only the member and the spaces after it.
		if (IsBlank(text, lineStart, member.Start) && IsBlank(text, member.End, lineEnd))
			return (lineStart, Math.Min(text.Length, lineEnd + LineBreakLength(text, lineEnd)));

		int end = member.End;

		while (end < text.Length && text[end] is ' ' or '\t')
			end++;

		return (member.Start, end);
	}

	// A statement that is on a line of its own: the line goes.
	private static (int, int)? FindStatementLine(string text, ScriptReference reference)
	{
		int lineStart = LineStart(text, reference.Start);
		int lineEnd = LineEnd(text, reference.Start + reference.Length);
		string line = text[lineStart..lineEnd].Trim();
		int quoteCount = line.Count(character => character == reference.Quote);

		// A call or an assignment with one string and nothing else on the line.
		if (quoteCount != 2 || line.Contains(';', StringComparison.Ordinal) || line.Contains("--", StringComparison.Ordinal))
			return null;

		int end = lineEnd + LineBreakLength(text, lineEnd);

		return (lineStart, Math.Min(end, text.Length));
	}

	// A call is added before the first statement of the script, so that it comes after the comment that opens the file.
	private static IReadOnlyList<ScriptTextEdit>? InsertLuaCall(string text, string function, string value)
	{
		List<LuaToken> tokens = LuaScanner.Scan(text);
		string newLine = NewLineOf(text);
		string statement = function + "(\"" + Escape(value, '"') + "\")" + newLine;

		if (tokens.Count == 0)
			return [new ScriptTextEdit(text.Length, 0, (text.Length > 0 && !text.EndsWith('\n') ? newLine : string.Empty) + statement)];

		return [new ScriptTextEdit(LineStart(text, tokens[0].Start), 0, statement)];
	}

	// A property is added on the line after the one that creates the level (title = Level.new()).
	private static IReadOnlyList<ScriptTextEdit>? InsertLuaProperty(string text, LuaLevelPropertyLocator locator, string value)
	{
		List<LuaToken> tokens = LuaScanner.Scan(text);

		foreach (string variable in ScriptReferenceReader.LevelVariables(tokens, locator.Level))
		{
			for (int i = 0; i + 2 < tokens.Count; i++)
			{
				if (tokens[i].Kind != LuaTokenKind.Name || tokens[i].Text != variable || tokens[i + 1] is not { Kind: LuaTokenKind.Punctuation, Text: "=" })
					continue;

				if (!ScriptReferenceReader.TryReadQualifiedName(tokens, i + 2, out string created, out _) || created != "Level.new")
					continue;

				int lineEnd = LineEnd(text, tokens[i + 2].End);
				string newLine = NewLineOf(text);

				return [new ScriptTextEdit(lineEnd, 0, newLine + variable + "." + locator.Property + " = \"" + Escape(value, '"') + "\"")];
			}
		}

		return null;
	}

	private static string NewLineOf(string text)
		=> text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

	private static int LineStart(string text, int position)
	{
		int index = text.LastIndexOf('\n', Math.Max(0, position - 1));

		return position == 0 ? 0 : index + 1;
	}

	// The end of a line: the position of its line break (before a carriage return), or the end of the text.
	private static int LineEnd(string text, int position)
	{
		int index = text.IndexOf('\n', position);

		if (index < 0)
			return text.Length;

		return index > 0 && text[index - 1] == '\r' ? index - 1 : index;
	}

	private static int LineBreakLength(string text, int lineEnd)
	{
		if (lineEnd >= text.Length)
			return 0;

		return text[lineEnd] == '\r' ? 2 : 1;
	}

	private static string IndentOf(string text, int position)
	{
		int start = LineStart(text, position);

		return IsBlank(text, start, position) ? text[start..position] : "    ";
	}

	private static bool IsBlank(string text, int start, int end)
	{
		for (int i = start; i < end; i++)
		{
			if (!char.IsWhiteSpace(text[i]))
				return false;
		}

		return true;
	}
}
