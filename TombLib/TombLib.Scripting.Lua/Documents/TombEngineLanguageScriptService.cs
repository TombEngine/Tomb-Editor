using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Lua.Parsing;

namespace TombLib.Scripting.Lua.Documents;

/// <summary>
/// Inserts generated Tomb Engine language strings into an existing Lua strings table. The service reads a snapshot of the document
/// and returns the edit; the host applies it in one undo step.
/// </summary>
public sealed partial class TombEngineLanguageScriptService
{
	[GeneratedRegex(@"TEN\.Flow\.SetStrings\s*\(\s*(?<name>[^)\s]+)\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
	private static partial Regex GetSetStringsRegex();

	private static readonly Regex SetStringsRegex = GetSetStringsRegex();

	/// <summary>
	/// Creates the edit that inserts a generated language entry into the strings table referenced by <c>TEN.Flow.SetStrings(...)</c>.
	/// </summary>
	/// <param name="documentUri">The language document.</param>
	/// <param name="document">The text of the language document.</param>
	/// <param name="languageScript">The generated language-table entry to insert.</param>
	/// <returns>The insertion, or <see langword="null"/> when no suitable strings table could be found.</returns>
	public LanguageScriptInsertion? InsertLanguageScript(DocumentUri documentUri, ITextSnapshot document, string languageScript)
	{
		string? stringsVariableName = TryGetStringsVariableName(document);

		if (stringsVariableName is null)
			return null;

		ITextLine? stringsStartLine = FindStringsStartLine(document, stringsVariableName);

		if (stringsStartLine is null)
			return null;

		ITextLine? stopLine = FindStringsStopLine(document, stringsStartLine);

		if (stopLine is null)
			return null;

		ITextLine? insertionLine = FindLanguageInsertionLine(document, stringsStartLine, stopLine);

		return insertionLine is not null
			? CreateInsertion(documentUri, document, languageScript, insertionLine)
			: CreateInsertionIntoEmptyTable(documentUri, document, languageScript, stopLine);
	}

	private static string GetText(ITextSnapshot document, ITextLine line)
		=> document.GetText(line.Offset, line.Length);

	private static string? TryGetStringsVariableName(ITextSnapshot document)
	{
		foreach (ITextLine line in document.Lines)
		{
			string lineText = LuaLineParser.StripLineComment(GetText(document, line));
			Match match = SetStringsRegex.Match(lineText);

			if (match.Success)
				return match.Groups["name"].Value;
		}

		return null;
	}

	private static ITextLine? FindStringsStartLine(ITextSnapshot document, string stringsVariableName)
	{
		Regex regex = CreateStringsStartRegex(stringsVariableName);

		foreach (ITextLine line in document.Lines)
		{
			if (regex.IsMatch(LuaLineParser.StripLineComment(GetText(document, line))))
				return line;
		}

		return null;
	}

	private static Regex CreateStringsStartRegex(string stringsVariableName)
		=> new(@"^\s*local\s+" + Regex.Escape(stringsVariableName) + @"\s*=", RegexOptions.Compiled);

	private static ITextLine? FindStringsStopLine(ITextSnapshot document, ITextLine stringsStartLine)
	{
		int bracketDepth = 0;
		bool foundOpeningBracket = false;
		LuaLineParserState parserState = default;

		for (int lineNumber = stringsStartLine.LineNumber; lineNumber <= document.LineCount; lineNumber++)
		{
			ITextLine line = document.GetLineByNumber(lineNumber);

			// Use the raw line text (not StripLineComment) so the structural enumerator can keep
			// long-string and long-comment continuation state in sync across lines. A multi-line
			// `[[...]]` entry inside the strings table would otherwise leak `{` / `}` characters
			// from the string body into our brace counter.
			string lineText = GetText(document, line);
			LuaLineParserState capturedState = parserState;

			foreach (char character in LuaLineParser.EnumerateStructuralCharacters(lineText, parserState, state => capturedState = state))
			{
				if (character == '{')
				{
					bracketDepth++;
					foundOpeningBracket = true;
				}
				else if (character == '}')
				{
					if (!foundOpeningBracket || bracketDepth == 0)
						return null;

					bracketDepth--;

					if (bracketDepth == 0)
						return line;
				}
			}

			parserState = capturedState;
		}

		return null;
	}

	private static ITextLine? FindLanguageInsertionLine(ITextSnapshot document, ITextLine stringsStartLine, ITextLine stopLine)
	{
		// Walk forward from the strings-table opener so we can keep parser continuation state in
		// lockstep, then pick the latest line that ends with `}` or `},` while not sitting inside
		// a long string or comment carried over from earlier lines.
		LuaLineParserState parserState = default;
		ITextLine? bestCandidate = null;

		for (int lineNumber = stringsStartLine.LineNumber; lineNumber <= stopLine.LineNumber; lineNumber++)
		{
			ITextLine line = document.GetLineByNumber(lineNumber);
			LuaLineParserState capturedState = parserState;
			bool insideLongBlockAtLineStart = parserState.Kind != LuaLineParserStateKind.None;

			// Drain the enumerator to advance parser state to the next line; ignore the chars.
			foreach (char _ in LuaLineParser.EnumerateStructuralCharacters(GetText(document, line), parserState, state => capturedState = state))
			{ }

			if (line.LineNumber <= stringsStartLine.LineNumber || line.LineNumber >= stopLine.LineNumber)
			{
				parserState = capturedState;
				continue;
			}

			if (!insideLongBlockAtLineStart)
			{
				string cleanLine = LuaLineParser.StripLineComment(GetText(document, line)).TrimEnd();

				if (cleanLine.EndsWith('}') || cleanLine.EndsWith("},"))
					bestCandidate = line;
			}

			parserState = capturedState;
		}

		return bestCandidate;
	}

	private static LanguageScriptInsertion CreateInsertion(DocumentUri documentUri, ITextSnapshot document, string languageScript, ITextLine insertionLine)
	{
		string cleanLine = LuaLineParser.StripLineComment(GetText(document, insertionLine)).TrimEnd();
		string newEntry = Environment.NewLine + languageScript;
		int lineEnd = insertionLine.Offset + insertionLine.Length;
		var edits = new List<TextEdit>();

		if (cleanLine.EndsWith('}'))
		{
			// The comma goes right after the closing brace, in front of a trailing comment; both inserts are measured on the original text.
			int commaOffset = insertionLine.Offset + cleanLine.Length;

			if (commaOffset == lineEnd)
				newEntry = "," + newEntry;
			else
				edits.Add(SnapshotEdits.Insert(document, commaOffset, ","));
		}

		edits.Add(SnapshotEdits.Insert(document, lineEnd, newEntry));

		return new LanguageScriptInsertion(new WorkspaceEdit([new TextDocumentEdit(documentUri, edits)]), insertionLine.LineNumber + 1);
	}

	private static LanguageScriptInsertion CreateInsertionIntoEmptyTable(DocumentUri documentUri, ITextSnapshot document, string languageScript, ITextLine stopLine)
	{
		TextEdit edit = SnapshotEdits.Insert(document, stopLine.Offset, languageScript + Environment.NewLine);

		return new LanguageScriptInsertion(new WorkspaceEdit([new TextDocumentEdit(documentUri, [edit])]), stopLine.LineNumber);
	}
}
