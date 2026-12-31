using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Integration;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.TRX.Writers;

/// <summary>
/// Produces the edits that level automation makes to a TRX game flow file: registering a level (one positional insert), renaming one and removing one. The methods read a
/// snapshot and return a workspace edit that the host applies in one undo step.
/// </summary>
/// <remarks>
/// <para>
/// A TRX file is never reserialized: comments, spacing and indentation of every byte that is not an insert stay. Registration finds the <c>levels</c> array with the
/// tolerant scanner and inserts one new level entry: the entry of the engine template for a regular level (<c>path</c>, <c>music_track</c> from the ambient sound of
/// the level, <c>lara_outfit</c>, a three-step <c>sequence</c> and empty <c>injections</c>). The last level of the array teaches the form only (the indentation, the line
/// endings, the key that holds the path, its folder and extension, the outfit); nothing level-specific is copied from it (no music, injections, FMV or statistics of
/// another level). When the array or the form cannot be found unambiguously nothing changes and the result says why; nothing is guessed.
/// </para>
/// </remarks>
public sealed class TrxScriptWriter
{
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
		string text = script.GetText(0, script.TextLength);

		if (!TrxLevelsLocator.TryFind(text, out TrxLevelsInfo info, out string failure))
			return new TrxRegistrationResult(null, failure);

		string newLine = FindNewLine(text);
		string? failureReason = null;
		(int Offset, string Insert)? planned = info.Elements.Count == 0 ? PlanFirst(text, info, level, newLine) : PlanNext(text, info, level, newLine, out failureReason);

		if (planned is not { } plan)
			return new TrxRegistrationResult(null, failureReason ?? "The game flow file has no level to learn the form from and no engine number to start one from.");

		TextEdit edit = SnapshotEdits.Insert(script, plan.Offset, plan.Insert);

		return new TrxRegistrationResult(SnapshotEdits.ToWorkspaceEdit(documentUri, edit), null, info.Elements.Count);
	}

	/// <summary>
	/// Adds the title of a new level to <c>strings.json5</c>, where TRX keeps the titles: its <c>levels</c> array is matched to the one of the game flow by position, so
	/// the entry goes at the end, where the new level of the game flow went.
	/// </summary>
	/// <param name="documentUri">The strings file.</param>
	/// <param name="strings">The text of the file.</param>
	/// <param name="levelName">The title of the new level.</param>
	/// <param name="levelIndex">The position of the new level in the game flow, which is the count of its levels before the insert.</param>
	/// <returns>The edit with the single insert, or the reason why the title could not be added (the edit is then <see langword="null"/>).</returns>
	public TrxRegistrationResult RegisterLevelTitle(DocumentUri documentUri, ITextSnapshot strings, string levelName, int levelIndex)
	{
		string text = strings.GetText(0, strings.TextLength);

		if (!TrxLevelsLocator.TryFind(text, out TrxLevelsInfo info, out string failure))
			return new TrxRegistrationResult(null, failure);

		// The titles are matched to the levels by position: a different count would put the title on another level.
		if (info.Elements.Count != levelIndex)
			return new TrxRegistrationResult(null, $"The file lists {info.Elements.Count} level titles for {levelIndex} levels, so the title of the new level cannot be matched by position.");

		string newLine = FindNewLine(text);
		string keyIndent = LeadingWhitespace(text, LineStart(text, info.ArrayStart));
		(int Offset, string Insert) plan;

		if (info.Elements.Count == 0)
		{
			string unit = DefaultUnit(keyIndent);

			plan = (info.ArrayStart + 1, newLine + keyIndent + unit + TitleEntry(levelName) + ClosingBracket(text, info, info.ArrayStart + 1, keyIndent, newLine));
		}
		else
		{
			TrxLevelElement last = info.Elements[^1];

			plan = PlaceAfter(text, info, last, LeadingWhitespace(text, LineStart(text, last.Start)) + TitleEntry(levelName), keyIndent, newLine);
		}

		return new TrxRegistrationResult(SnapshotEdits.ToWorkspaceEdit(documentUri, SnapshotEdits.Insert(strings, plan.Offset, plan.Insert)), null, info.Elements.Count);
	}

	private static string TitleEntry(string levelName)
		=> "{\"title\": " + Quote(levelName) + "},";

	/// <summary>
	/// Determines whether a level is in the scripts: a title of either file is its name, or, for an entry that has no title in either file, the comment above the entry. A renamed level keeps the comment with its old
	/// name, which is nobody's name then.
	/// </summary>
	/// <param name="script">The text of the game flow file.</param>
	/// <param name="strings">The text of the strings file, or <see langword="null"/> when the engine has none.</param>
	/// <param name="levelName">The name of the level.</param>
	/// <returns><see langword="true"/> when the level is there.</returns>
	public bool HasLevel(ITextSnapshot script, ITextSnapshot? strings, string levelName)
	{
		string text = script.GetText(0, script.TextLength);
		string titles = strings?.GetText(0, strings.TextLength) ?? string.Empty;

		if (TRXLevelNameParser.FindTitles(text).Concat(TRXLevelNameParser.FindTitles(titles)).Any(title => title.Name == levelName))
			return true;

		if (!TrxLevelsLocator.TryFind(text, out TrxLevelsInfo info, out _))
			return false;

		// Titles of another count belong to no entry for sure, so they do not hide the comments.
		TrxLevelsInfo? titleInfo = strings is not null && TrxLevelsLocator.TryFind(titles, out TrxLevelsInfo found, out _) && found.Elements.Count == info.Elements.Count ? found : null;

		return FindLevelsByComment(text, info, titles, titleInfo, levelName).Count > 0;
	}

	/// <summary>
	/// Removes a level: its entry in the <c>levels</c> array of the game flow, with the comment line above it that names it, and the entry at the same position of <c>strings.json5</c>, where TRX 1.x
	/// keeps the titles. The rest of both files stays as it is.
	/// </summary>
	/// <param name="scriptUri">The game flow file.</param>
	/// <param name="script">The text of the game flow file.</param>
	/// <param name="stringsUri">The strings file.</param>
	/// <param name="strings">The text of the strings file, or <see langword="null"/> when the engine has none.</param>
	/// <param name="levelName">The name of the level: its title, or, for an entry that has no title in either file, the name in the comment above it.</param>
	/// <returns>The edit of both files, or the reason why the level could not be found unambiguously (the edit is then <see langword="null"/>).</returns>
	public TrxRegistrationResult RemoveLevel(DocumentUri scriptUri, ITextSnapshot script, DocumentUri stringsUri, ITextSnapshot? strings, string levelName)
	{
		string text = script.GetText(0, script.TextLength);

		if (!TrxLevelsLocator.TryFind(text, out TrxLevelsInfo info, out string failure))
			return new TrxRegistrationResult(null, failure);

		string titles = strings?.GetText(0, strings.TextLength) ?? string.Empty;
		TrxLevelsInfo? titleInfo = null;

		if (strings is not null)
		{
			if (!TrxLevelsLocator.TryFind(titles, out TrxLevelsInfo found, out failure))
				return new TrxRegistrationResult(null, failure);

			// The titles are matched to the levels by position: with a different count the entry of another level would go.
			if (found.Elements.Count != info.Elements.Count)
				return new TrxRegistrationResult(null, $"The strings file lists {found.Elements.Count} level titles for {info.Elements.Count} levels, so the level cannot be matched by position.");

			titleInfo = found;
		}

		List<int> matches = FindLevels(info, index => ReadText(text, info.Elements[index], "title") == levelName || (titleInfo is not null && ReadText(titles, titleInfo.Elements[index], "title") == levelName));

		if (matches.Count == 0)
			matches = FindLevelsByComment(text, info, titles, titleInfo, levelName);

		if (matches is not [int position])
			return new TrxRegistrationResult(null, matches.Count == 0 ? "No entry of the levels array has the name." : "Several entries of the levels array have the name.");

		var changes = new List<WorkspaceChange> { new TextDocumentEdit(scriptUri, DeleteElement(script, text, info, position)) };

		if (strings is not null && titleInfo is not null)
			changes.Add(new TextDocumentEdit(stringsUri, DeleteElement(strings, titles, titleInfo, position)));

		return new TrxRegistrationResult(new WorkspaceEdit(changes), null, info.Elements.Count);
	}

	// The title is what the game shows, so the comment, which a rename does not change, counts only for an entry without one.
	private static List<int> FindLevelsByComment(string text, TrxLevelsInfo info, string titles, TrxLevelsInfo? titleInfo, string levelName)
		=> FindLevels(info, index => ReadText(text, info.Elements[index], "title") is null && (titleInfo is null || ReadText(titles, titleInfo.Elements[index], "title") is null)
			&& CommentAbove(text, info.Elements[index]) is { } comment && comment.Name == levelName);

	private static List<int> FindLevels(TrxLevelsInfo info, Predicate<int> isMatch)
	{
		var matches = new List<int>();

		for (int i = 0; i < info.Elements.Count; i++)
		{
			if (isMatch(i))
				matches.Add(i);
		}

		return matches;
	}

	// The value of a text property of the level object itself, not of an object inside it.
	private static string? ReadText(string text, TrxLevelElement element, string name)
	{
		string objectText = text[element.Start..element.End];

		foreach ((string key, string value) in TextProperties(objectText))
		{
			if (key == name)
				return TRXLevelNameParser.Unescape(value);
		}

		return null;
	}

	// The comment line right above a level object that names it, with the start of its line.
	private static (int Start, string Name)? CommentAbove(string text, TrxLevelElement element)
	{
		int lineStart = LineStart(text, element.Start);

		if (lineStart == 0)
			return null;

		int previousStart = PreviousLineStart(text, lineStart);

		return TRXLevelNameParser.ReadLevelComment(text[previousStart..LineEndWithoutBreak(text, previousStart)]) is { } name ? (previousStart, name) : null;
	}

	// The lines of the object go as a whole when nothing else is on them; the comma goes with the object, or, after the last object of a file that has no comma there, the comma before it.
	private static List<TextEdit> DeleteElement(ITextSnapshot snapshot, string text, TrxLevelsInfo info, int index)
	{
		TrxLevelElement element = info.Elements[index];
		int start = element.Start;
		int end = element.CommaEnd ?? element.End;
		int lineStart = LineStart(text, start);
		int lineEnd = LineEndWithoutBreak(text, end);
		bool hasOwnLines = string.IsNullOrWhiteSpace(text[lineStart..start]) && (text[end..lineEnd].Trim() is { Length: 0 } || text[end..lineEnd].TrimStart().StartsWith("//", StringComparison.Ordinal));

		if (hasOwnLines)
		{
			start = CommentAbove(text, element)?.Start ?? lineStart;
			end = lineEnd;

			if (end < text.Length)
				end += text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? 2 : 1;
		}

		var edits = new List<TextEdit>();

		if (element.CommaEnd is null && index > 0 && info.Elements[index - 1].CommaEnd is { } comma)
			edits.Add(Delete(snapshot, comma - 1, comma));

		edits.Add(Delete(snapshot, start, end));

		return edits;
	}

	private static TextEdit Delete(ITextSnapshot snapshot, int start, int end)
		=> Replace(snapshot, start, end, string.Empty);

	private static TextEdit Replace(ITextSnapshot snapshot, int start, int end, string text)
		=> new(new TextPositionRange(SnapshotEdits.GetPosition(snapshot, start), SnapshotEdits.GetPosition(snapshot, end)), text);

	/// <summary>
	/// Renames a level by replacing the value of its <c>"title"</c> property. Only the first property with that value changes, and nothing else on its line.
	/// </summary>
	/// <param name="documentUri">The game flow file.</param>
	/// <param name="script">The text of the file.</param>
	/// <param name="oldName">The current level name.</param>
	/// <param name="newName">The new level name.</param>
	/// <returns>The edit, or <see langword="null"/> when no <c>"title"</c> property holds <paramref name="oldName"/>.</returns>
	public WorkspaceEdit? RenameLevelScript(DocumentUri documentUri, ITextSnapshot script, string oldName, string newName)
	{
		string text = script.GetText(0, script.TextLength);

		foreach ((string name, int start, int length) in TRXLevelNameParser.FindTitles(text))
		{
			if (name == oldName)
				return newName == oldName ? null : SnapshotEdits.ToWorkspaceEdit(documentUri, Replace(script, start, start + length, Quote(newName, text[start])));
		}

		return null;
	}

	// The entry goes after the last level object: after its comma and the rest of its line when it has a comma (the new entry then ends with a comma, the style of the
	// file), else right after the object with the comma that the previous entry needs in the same insert. The neighbor teaches the form only: the indentation, the
	// spelling of the path key, the folder and the extension of the path, and the outfit. What the entry holds is the entry of the engine template for a regular level.
	private static (int Offset, string Insert)? PlanNext(string text, TrxLevelsInfo info, LevelRegistration level, string newLine, out string? failure)
	{
		failure = null;

		TrxLevelElement last = info.Elements[^1];

		int lineStart = LineStart(text, last.Start);
		string indent = LeadingWhitespace(text, lineStart);
		string keyIndent = LeadingWhitespace(text, LineStart(text, info.ArrayStart));
		string unit = indent.Length > keyIndent.Length && indent.StartsWith(keyIndent, StringComparison.Ordinal) ? indent[keyIndent.Length..] : DefaultUnit(keyIndent);

		if (!TryReadNeighbor(text[last.Start..last.End], out Neighbor neighbor))
		{
			failure = "The last level of the game flow has no \"path\" to learn the form of a level from, so the new level was not added.";

			return null;
		}

		string comment = NextLevelComment(text, lineStart, info.Elements.Count, level);
		string? outfit = neighbor.Outfit ?? (info.Engine is { } engine ? OutfitOf(engine) : null);
		string path = neighbor.PathFolder + level.DataFileName + (neighbor.PathExtension.Length > 0 ? neighbor.PathExtension : ExtensionOf(info.Engine));
		string entry = (comment.Length > 0 ? comment + newLine : string.Empty) + BuildEntry(indent, unit, neighbor.PathKey, path, level.AmbientSoundId, outfit, newLine);

		return PlaceAfter(text, info, last, entry, keyIndent, newLine);
	}

	// The entry goes after the last object: after its comma and the rest of its line when it has a comma, else right after the object with the comma that the previous
	// entry needs in the same insert (the new entry then follows the style of the file: no trailing comma).
	private static (int Offset, string Insert) PlaceAfter(string text, TrxLevelsInfo info, TrxLevelElement last, string entry, string keyIndent, string newLine)
	{
		if (last.CommaEnd is { } commaEnd)
		{
			int rest = text.AsSpan(commaEnd).IndexOfAny('\r', '\n');
			int position = ClosesOnLine(text, info, commaEnd) ? commaEnd : (rest < 0 ? text.Length : commaEnd + rest);

			return (position, newLine + entry + ClosingBracket(text, info, position, keyIndent, newLine));
		}

		return (last.End, "," + newLine + entry.TrimEnd(',') + ClosingBracket(text, info, last.End, keyIndent, newLine));
	}

	// An empty array: the entry is the entry of the template of the engine, from the engine number of the file.
	private static (int Offset, string Insert)? PlanFirst(string text, TrxLevelsInfo info, LevelRegistration level, string newLine)
	{
		if (info.Engine is not { } engine)
			return null;

		string keyIndent = LeadingWhitespace(text, LineStart(text, info.ArrayStart));
		string unit = DefaultUnit(keyIndent);
		string entry = BuildEntry(keyIndent + unit, unit, "path", level.DataFileName + ExtensionOf(engine), level.AmbientSoundId, OutfitOf(engine), newLine);

		return (info.ArrayStart + 1, newLine + entry + ClosingBracket(text, info, info.ArrayStart + 1, keyIndent, newLine));
	}

	// The entry of a regular level of the engine template: the path, the music track, the outfit, a loop that ends with the statistics, and no injections of its own.
	// The comma after the closing brace is the style of the templates; the caller removes it for an array without trailing commas.
	private static string BuildEntry(string indent, string unit, string pathKey, string path, int musicTrack, string? outfit, string newLine)
	{
		string inner = indent + unit;
		var entry = new StringBuilder();

		_ = entry.Append(indent).Append('{').Append(newLine)
			.Append(inner).Append('"').Append(pathKey).Append("\": ").Append(Quote(path)).Append(',').Append(newLine)
			.Append(inner).Append("\"music_track\": ").Append(musicTrack.ToString(CultureInfo.InvariantCulture)).Append(',').Append(newLine);

		if (outfit is not null)
			_ = entry.Append(inner).Append("\"lara_outfit\": ").Append(Quote(outfit)).Append(',').Append(newLine);

		_ = entry.Append(inner).Append("\"sequence\": [").Append(newLine)
			.Append(inner).Append(unit).Append("{\"type\": \"loop_game\"},").Append(newLine)
			.Append(inner).Append(unit).Append("{\"type\": \"level_stats\"},").Append(newLine)
			.Append(inner).Append(unit).Append("{\"type\": \"level_complete\"},").Append(newLine)
			.Append(inner).Append("],").Append(newLine)
			.Append(inner).Append("\"injections\": [],").Append(newLine)
			.Append(indent).Append("},");

		return entry.ToString();
	}

	// The bracket that closes the array sits on its own line at the indentation of the key when the file had it on the line of the insert.
	private static string ClosingBracket(string text, TrxLevelsInfo info, int position, string keyIndent, string newLine)
		=> ClosesOnLine(text, info, position) ? newLine + keyIndent : string.Empty;

	// The array closes before the next line break after the position, so the insert would glue the bracket to the new entry.
	private static bool ClosesOnLine(string text, TrxLevelsInfo info, int position)
		=> info.ArrayEnd >= position && text.AsSpan(position, info.ArrayEnd - position).IndexOfAny('\r', '\n') < 0;

	private static string DefaultUnit(string keyIndent)
		=> keyIndent.Contains('\t', StringComparison.Ordinal) ? "\t" : "    ";

	private static string ExtensionOf(int? engine)
		=> engine == 1 ? ".phd" : ".tr2";

	private static string? OutfitOf(int engine)
		=> engine is 1 or 2 or 3 ? "tr" + engine.ToString(CultureInfo.InvariantCulture) + "_classic" : null;

	// The comment line above the last level object that names it ("// Level 3: Caves") gives the comment of the new one, numbered after it.
	private static string NextLevelComment(string text, int elementLineStart, int count, LevelRegistration level)
	{
		if (elementLineStart == 0)
			return string.Empty;

		int previousStart = PreviousLineStart(text, elementLineStart);
		string previous = text[previousStart..LineEndWithoutBreak(text, previousStart)];

		if (s_levelComment.Match(previous) is not { Success: true } match)
			return string.Empty;

		int number = int.TryParse(match.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) ? parsed + 1 : count + 1;

		return $"{match.Groups["indent"].Value}// Level {number.ToString(CultureInfo.InvariantCulture)}: {level.LevelName}";
	}

	// What the last level object tells about the form of the file: the key that holds its path ("path", or the old "file"), the folder and the extension of the path, and
	// its outfit. A level without such a key (a computed or missing path) is not a form to learn from.
	private static bool TryReadNeighbor(string objectText, out Neighbor neighbor)
	{
		string? key = null;
		string? path = null;
		string? outfit = null;

		foreach ((string name, string value) in TextProperties(objectText))
		{
			if (name is "path" or "file" && path is null)
			{
				key = name;
				path = value;
			}
			else if (name == "lara_outfit")
			{
				outfit = value;
			}
		}

		if (key is null || path is null)
		{
			neighbor = default;

			return false;
		}

		int slash = path.LastIndexOfAny(['/', '\\']);

		neighbor = new Neighbor(key, slash < 0 ? string.Empty : path[..(slash + 1)], Path.GetExtension(path), outfit);

		return true;
	}

	// The properties of an object whose value is a string, without those of the objects and arrays inside it.
	private static IEnumerable<(string Name, string Value)> TextProperties(string objectText)
	{
		List<TrxToken> tokens = TrxTokenizer.Tokenize(objectText);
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

			yield return (TrxLevelsLocator.Unquote(objectText.Substring(token.Start, token.Length)), TrxLevelsLocator.Unquote(objectText.Substring(tokens[i + 2].Start, tokens[i + 2].Length)));
		}
	}

	private static string Quote(string value, char quote = '"')
		=> quote + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace(quote.ToString(), "\\" + quote, StringComparison.Ordinal) + quote;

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

	// The start of the line above the one that starts at the offset, which is not the first one.
	private static int PreviousLineStart(string text, int lineStart)
		=> LineStart(text, text[lineStart - 1] == '\n' && lineStart > 1 && text[lineStart - 2] == '\r' ? lineStart - 2 : lineStart - 1);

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

	private readonly record struct Neighbor(string PathKey, string PathFolder, string PathExtension, string? Outfit);
}

/// <summary>
/// The result of registering a level in a TRX game flow file, or of removing one.
/// </summary>
/// <param name="Edit">The edit, or <see langword="null"/> when nothing could be changed.</param>
/// <param name="Failure">Why nothing was changed, or <see langword="null"/> when the edit exists.</param>
/// <param name="LevelCount">The count of levels the array listed before the change, which is the position of a new one; 0 when there is no edit.</param>
public sealed record TrxRegistrationResult(WorkspaceEdit? Edit, string? Failure, int LevelCount = 0);
