using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Integration;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.TRX.Writers;

/// <summary>
/// Produces the edits that level automation makes to a TRX game flow file: registering a level (one positional insert) and renaming one. The methods read a
/// snapshot and return a workspace edit that the host applies in one undo step.
/// </summary>
/// <remarks>
/// <para>
/// A TRX file is never reserialized: comments, spacing and indentation of every byte that is not an insert stay. Registration finds the <c>levels</c> array with the
/// tolerant scanner, and the new entry is a copy of the last level object of the array with the value of <c>path</c> (and of <c>title</c>, when the object has one)
/// replaced, so it has exactly the fields, the order, the spacing and the indentation of its neighbour, which is the form the game flow of the engine accepts. When
/// the array cannot be found unambiguously nothing changes and the result says why; nothing is guessed.
/// </para>
/// </remarks>
public sealed class TrxScriptWriter
{
	private static readonly CommentSyntax s_commentSyntax = new("//", null, StringLiteralStyles.DoubleQuoted);
	private static readonly Regex s_levelComment = new(@"^(?<indent>\s*)//\s*Level\s+(?<number>\d+)\s*:\s*(?<name>.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>
	/// Registers a level by adding an entry to the <c>levels</c> array: one insert after the last level object.
	/// </summary>
	/// <param name="documentUri">The game flow file.</param>
	/// <param name="script">The text of the file.</param>
	/// <param name="level">The level.</param>
	/// <returns>The edit with the single insert, or the reason why the entry could not be added unambiguously (the edit is then <see langword="null"/>).</returns>
	public TrxRegistrationResult RegisterLevelScript(DocumentUri documentUri, ITextSnapshot script, LevelRegistration level)
	{
		ArgumentNullException.ThrowIfNull(documentUri);
		ArgumentNullException.ThrowIfNull(script);
		ArgumentNullException.ThrowIfNull(level);

		string text = script.GetText(0, script.TextLength);

		if (!TrxLevelsLocator.TryFind(text, out TrxLevelsInfo info, out string failure))
			return new TrxRegistrationResult(null, failure);

		string newLine = FindNewLine(text);
		(int offset, string insert)? planned = info.Elements.Count == 0 ? PlanFirst(text, info, level, newLine) : PlanNext(text, info, level, newLine);

		if (planned is not { } plan)
			return new TrxRegistrationResult(null, "The game flow file has no level to copy and no engine number to start one from.");

		TextEdit edit = SnapshotEdits.Insert(script, plan.offset, plan.insert);

		return new TrxRegistrationResult(SnapshotEdits.ToWorkspaceEdit(documentUri, edit), null);
	}

	/// <summary>
	/// Renames a level by replacing the value of its <c>"title"</c> property. Only the first property with that value changes.
	/// </summary>
	/// <param name="documentUri">The game flow file.</param>
	/// <param name="script">The text of the file.</param>
	/// <param name="oldName">The current level name.</param>
	/// <param name="newName">The new level name.</param>
	/// <returns>The edit, or <see langword="null"/> when no <c>"title"</c> property holds <paramref name="oldName"/>.</returns>
	public WorkspaceEdit? RenameLevelScript(DocumentUri documentUri, ITextSnapshot script, string oldName, string newName)
	{
		TextEdit? edit = SnapshotEdits.RenameFirstMatchingLine(
			script,
			TRXLevelNameParser.LevelPropertyRegex,
			lineText => TRXLevelNameParser.ExtractTitleName(CommentOperations.RemoveComments(lineText, s_commentSyntax)),
			oldName,
			newName);

		return SnapshotEdits.ToWorkspaceEdit(documentUri, edit);
	}

	// The entry goes after the last level object: after its comma and the rest of its line when it has a comma (the new entry then ends with a comma, the style of the
	// file), else right after the object with the comma that the previous entry needs in the same insert.
	private static (int Offset, string Insert)? PlanNext(string text, TrxLevelsInfo info, LevelRegistration level, string newLine)
	{
		TrxLevelElement last = info.Elements[^1];

		int lineStart = LineStart(text, last.Start);
		string indent = LeadingWhitespace(text, lineStart);
		string copy = ReplaceValues(text[last.Start..last.End], level);
		string comment = NextLevelComment(text, lineStart, info.Elements.Count, level);
		string entry = (comment.Length > 0 ? comment + newLine : string.Empty) + indent + copy;

		if (last.CommaEnd is { } commaEnd)
		{
			// The array closes on the same line as the last comma: the insert follows the comma, so the bracket stays behind the new entry.
			int rest = text.AsSpan(commaEnd).IndexOfAny('\r', '\n');
			bool closesOnLine = info.ArrayEnd < (rest < 0 ? text.Length : commaEnd + rest);
			int position = closesOnLine ? commaEnd : (rest < 0 ? text.Length : commaEnd + rest);

			return (position, newLine + entry + ",");
		}

		return (last.End, "," + newLine + entry);
	}

	// An empty array: the entry is the shape of the template of the engine, from the engine number of the file.
	private static (int Offset, string Insert)? PlanFirst(string text, TrxLevelsInfo info, LevelRegistration level, string newLine)
	{
		if (info.Engine is not { } engine)
			return null;

		int lineStart = LineStart(text, info.ArrayStart);
		string key = LeadingWhitespace(text, lineStart);
		string unit = key.Length > 0 ? key : "    ";
		string indent = key + unit;
		string inner = indent + unit;
		string path = Quote(level.DataFileName);

		var entry = new StringBuilder();

		_ = entry.Append(indent).Append('{').Append(newLine)
			.Append(inner).Append("\"path\": ").Append(path).Append(',').Append(newLine)
			.Append(inner).Append("\"lara_outfit\": \"tr").Append(engine.ToString(CultureInfo.InvariantCulture)).Append("_classic\",").Append(newLine)
			.Append(inner).Append("\"sequence\": [").Append(newLine)
			.Append(inner).Append(unit).Append("{\"type\": \"loop_game\"},").Append(newLine)
			.Append(inner).Append(unit).Append("{\"type\": \"level_stats\"},").Append(newLine)
			.Append(inner).Append(unit).Append("{\"type\": \"level_complete\"},").Append(newLine)
			.Append(inner).Append("],").Append(newLine)
			.Append(indent).Append("},");

		return (info.ArrayStart + 1, newLine + entry);
	}

	// The comment line above the last level object that names it ("// Level 3: Caves") gives the comment of the new one, numbered after it.
	private static string NextLevelComment(string text, int elementLineStart, int count, LevelRegistration level)
	{
		if (elementLineStart == 0)
			return string.Empty;

		int previousStart = LineStart(text, elementLineStart - 1);
		string previous = text[previousStart..LineEndWithoutBreak(text, previousStart)];

		if (s_levelComment.Match(previous) is not { Success: true } match)
			return string.Empty;

		int number = int.TryParse(match.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) ? parsed + 1 : count + 1;

		return $"{match.Groups["indent"].Value}// Level {number.ToString(CultureInfo.InvariantCulture)}: {level.LevelName}";
	}

	// The copy of the last level object with the file name of the level in its path (with the extension the neighbour uses) and its name in its title, when it has one.
	private static string ReplaceValues(string objectText, LevelRegistration level)
	{
		List<TrxToken> tokens = TrxTokenizer.Tokenize(objectText);
		var replacements = new List<(int Start, int Length, string Text)>();
		int depth = 0;

		for (int i = 0; i < tokens.Count; i++)
		{
			TrxToken token = tokens[i];

			if (token.Kind == TrxTokenKind.Punctuation)
			{
				char c = objectText[token.Start];

				if (c is '{' or '[')
					depth++;
				else if (c is '}' or ']')
					depth--;

				continue;
			}

			if (token.IsComment || depth != 1 || i + 2 >= tokens.Count || tokens[i + 1].Kind != TrxTokenKind.Punctuation || objectText[tokens[i + 1].Start] != ':' || tokens[i + 2].Kind != TrxTokenKind.String)
				continue;

			string key = TrxLevelsLocator.Unquote(objectText.Substring(token.Start, token.Length));
			TrxToken value = tokens[i + 2];

			if (key == "path")
			{
				string old = TrxLevelsLocator.Unquote(objectText.Substring(value.Start, value.Length));

				replacements.Add((value.Start, value.Length, Quote(level.DataFileName + Path.GetExtension(old))));
			}
			else if (key == "title")
			{
				replacements.Add((value.Start, value.Length, Quote(level.LevelName)));
			}
		}

		var copy = new StringBuilder(objectText);

		for (int i = replacements.Count - 1; i >= 0; i--)
			_ = copy.Remove(replacements[i].Start, replacements[i].Length).Insert(replacements[i].Start, replacements[i].Text);

		return copy.ToString();
	}

	private static string Quote(string value)
		=> "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

	private static string FindNewLine(string text)
	{
		int index = text.AsSpan().IndexOfAny('\r', '\n');

		if (index < 0)
			return "\n";

		return text[index] == '\r' && index + 1 < text.Length && text[index + 1] == '\n' ? "\r\n" : text[index].ToString();
	}

	private static int LineStart(string text, int offset)
	{
		int i = offset;

		while (i > 0 && text[i - 1] is not ('\r' or '\n'))
			i--;

		return i;
	}

	private static int LineEndWithoutBreak(string text, int lineStart)
	{
		int end = text.AsSpan(lineStart).IndexOfAny('\r', '\n');

		return end < 0 ? text.Length : lineStart + end;
	}

	private static string LeadingWhitespace(string text, int lineStart)
	{
		int i = lineStart;

		while (i < text.Length && text[i] is ' ' or '\t')
			i++;

		return text[lineStart..i];
	}
}

/// <summary>
/// The result of registering a level in a TRX game flow file.
/// </summary>
/// <param name="Edit">The edit with the single insert, or <see langword="null"/> when nothing could be added.</param>
/// <param name="Failure">Why nothing was added, or <see langword="null"/> when the edit exists.</param>
public sealed record TrxRegistrationResult(WorkspaceEdit? Edit, string? Failure);
