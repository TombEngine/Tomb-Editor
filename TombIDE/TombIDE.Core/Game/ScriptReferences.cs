using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.Core.Engines;
using TombLib.Utils;

namespace TombIDE.Core.Game;

/// <summary>
/// The place in a script where a picture is named: the characters between the quotes of the string, with the name that they spell.
/// </summary>
/// <param name="Value">The name, with the escapes of the string decoded.</param>
/// <param name="Start">The position of the first character after the opening quote.</param>
/// <param name="Length">The number of characters between the quotes.</param>
/// <param name="Quote">The quote of the string.</param>
public sealed record ScriptReference(string Value, int Start, int Length, char Quote);

/// <summary>
/// A change of a text that replaces a part of it.
/// </summary>
/// <param name="Offset">The position of the first character that is replaced.</param>
/// <param name="Length">The number of characters that are replaced.</param>
/// <param name="Text">The new text.</param>
public readonly record struct ScriptTextEdit(int Offset, int Length, string Text);

/// <summary>
/// A place in a script, where the Scripting Studio puts the caret: the file, and the line and column counted from 0 as the text positions of the studio are (a column counts the UTF-16 units of the line).
/// </summary>
/// <param name="File">The full path of the script.</param>
/// <param name="Line">The line, from 0.</param>
/// <param name="Column">The column in the line, from 0.</param>
public sealed record ScriptLocation(string File, int Line, int Column)
{
	/// <summary>
	/// Makes the location of a position in a text.
	/// </summary>
	/// <param name="file">The full path of the script.</param>
	/// <param name="text">The text of the script.</param>
	/// <param name="offset">The position in the text; beyond its end it is the end.</param>
	/// <returns>The location.</returns>
	public static ScriptLocation At(string file, string text, int offset)
	{
		offset = Math.Clamp(offset, 0, text.Length);

		int line = 0;
		int lineStart = 0;

		for (int i = 0; i < offset; i++)
		{
			if (text[i] != '\n')
				continue;

			line++;
			lineStart = i + 1;
		}

		return new ScriptLocation(file, line, offset - lineStart);
	}
}

/// <summary>
/// Reads which picture a script names: the name that a game flow file or a Lua script gives for a slot, with its place in the text.
/// </summary>
public static class ScriptReferenceReader
{
	/// <summary>
	/// Finds the name of a picture in the text of a script.
	/// </summary>
	/// <param name="text">The text of the script.</param>
	/// <param name="locator">Where the script names the picture.</param>
	/// <returns>The name and its place, or <see langword="null"/> when the script does not name a picture there.</returns>
	public static ScriptReference? Find(string text, ScriptReferenceLocator locator) => locator switch
	{
		GameflowJsonPathLocator json => FindJson(text, json.JsonPath),
		LuaCallLocator call => FindLuaCall(text, call.Function),
		LuaLevelPropertyLocator property => FindLuaProperty(text, property),
		_ => null
	};

	internal static ScriptReference? FindJson(string text, string path)
	{
		if (Json5Scanner.Parse(text) is not { Kind: Json5Kind.Object } root)
			return null;

		Json5Node? node = Resolve(root, path);

		return node is { Kind: Json5Kind.String } ? new ScriptReference(node.Text, node.Start + 1, node.End - node.Start - 2, node.Quote) : null;
	}

	// The value that a path leads to: property names separated by dots; a filter in brackets selects the first element of an array whose properties have the values.
	internal static Json5Node? Resolve(Json5Node root, string path)
	{
		Json5Node current = root;

		foreach (string segment in SplitPath(path))
		{
			(string name, IReadOnlyList<(string Key, string Value)> filters) = ParseSegment(segment);

			if (current.Kind != Json5Kind.Object || current.Find(name) is not { } member)
				return null;

			current = member.Value;

			if (filters.Count == 0)
				continue;

			if (current.Kind != Json5Kind.Array)
				return null;

			Json5Node? selected = current.Items.FirstOrDefault(item => Matches(item, filters));

			if (selected is null)
				return null;

			current = selected;
		}

		return current;
	}

	internal static IEnumerable<string> SplitPath(string path)
	{
		int depth = 0;
		int start = 0;

		for (int i = 0; i < path.Length; i++)
		{
			if (path[i] == '[')
			{
				depth++;
			}
			else if (path[i] == ']')
			{
				depth--;
			}
			else if (path[i] == '.' && depth == 0)
			{
				yield return path[start..i];

				start = i + 1;
			}
		}

		yield return path[start..];
	}

	internal static (string Name, IReadOnlyList<(string Key, string Value)> Filters) ParseSegment(string segment)
	{
		int open = segment.IndexOf('[', StringComparison.Ordinal);

		if (open < 0)
			return (segment, []);

		string name = segment[..open];
		string body = segment[(open + 1)..segment.LastIndexOf(']')];
		var filters = new List<(string, string)>();

		foreach (string part in body.Split(',', StringSplitOptions.RemoveEmptyEntries))
		{
			int equals = part.IndexOf('=', StringComparison.Ordinal);

			if (equals > 0)
				filters.Add((part[..equals].Trim(), part[(equals + 1)..].Trim()));
		}

		return (name, filters);
	}

	private static bool Matches(Json5Node item, IReadOnlyList<(string Key, string Value)> filters)
		=> item.Kind == Json5Kind.Object && filters.All(filter => item.Find(filter.Key)?.Value is { Kind: Json5Kind.String or Json5Kind.Literal } value && value.Text == filter.Value);

	private static ScriptReference? FindLuaCall(string text, string function)
	{
		List<LuaToken> tokens = LuaScanner.Scan(text);

		for (int i = 0; i < tokens.Count; i++)
		{
			if (!TryReadQualifiedName(tokens, i, out string name, out int next) || name != function)
				continue;

			// The argument is a string in parentheses, or the string itself (the call syntax without them).
			int argument = next < tokens.Count && tokens[next] is { Kind: LuaTokenKind.Punctuation, Text: "(" } ? next + 1 : next;

			if (argument < tokens.Count && tokens[argument].Kind == LuaTokenKind.String)
				return ToReference(tokens[argument]);
		}

		return null;
	}

	private static ScriptReference? FindLuaProperty(string text, LuaLevelPropertyLocator locator)
	{
		List<LuaToken> tokens = LuaScanner.Scan(text);

		foreach (string variable in LevelVariables(tokens, locator.Level))
		{
			for (int i = 0; i < tokens.Count; i++)
			{
				if (!TryReadQualifiedName(tokens, i, out string name, out int next) || name != variable + "." + locator.Property)
					continue;

				if (next + 1 < tokens.Count && tokens[next] is { Kind: LuaTokenKind.Punctuation, Text: "=" } && tokens[next + 1].Kind == LuaTokenKind.String)
					return ToReference(tokens[next + 1]);
			}
		}

		return null;
	}

	// The variables that can hold the level: the one that is named, and the one that the first Flow.AddLevel call adds.
	internal static IEnumerable<string> LevelVariables(List<LuaToken> tokens, string named)
	{
		yield return named;

		for (int i = 0; i < tokens.Count; i++)
		{
			if (!TryReadQualifiedName(tokens, i, out string name, out int next) || name != "Flow.AddLevel")
				continue;

			if (next + 1 < tokens.Count && tokens[next] is { Kind: LuaTokenKind.Punctuation, Text: "(" } && tokens[next + 1].Kind == LuaTokenKind.Name && tokens[next + 1].Text != named)
				yield return tokens[next + 1].Text;

			yield break;
		}
	}

	// Reads a name with dots (Flow.SetIntroImagePath) that starts at a token, but not one that is the middle of a longer name.
	internal static bool TryReadQualifiedName(List<LuaToken> tokens, int index, out string name, out int next)
	{
		name = string.Empty;
		next = index;

		if (tokens[index].Kind != LuaTokenKind.Name || (index > 0 && tokens[index - 1] is { Kind: LuaTokenKind.Punctuation, Text: "." or ":" }))
			return false;

		name = tokens[index].Text;
		next = index + 1;

		while (next + 1 < tokens.Count && tokens[next] is { Kind: LuaTokenKind.Punctuation, Text: "." } && tokens[next + 1].Kind == LuaTokenKind.Name)
		{
			name += "." + tokens[next + 1].Text;
			next += 2;
		}

		return true;
	}

	private static ScriptReference ToReference(LuaToken token)
		=> new(token.Text, token.Start, token.End - token.Start, token.Quote);
}
