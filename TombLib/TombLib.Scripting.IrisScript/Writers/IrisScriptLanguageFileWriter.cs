using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Text.RegularExpressions;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.Editing;

namespace TombLib.Scripting.IrisScript.Writers;

/// <summary>
/// Produces the edits that level automation makes to an IrisScript language file (<c>English.txt</c> and the NG language
/// file): a new level name, a new NG string and a renamed string. Every method reads a snapshot and returns a workspace edit
/// that the host applies in one undo step; <see langword="null"/> means there is nothing to change.
/// </summary>
public sealed class IrisScriptLanguageFileWriter
{
	private static readonly Regex s_numberedLineRegex = new(@"^(\d+):");

	private readonly IIrisScriptCommandService _commandService;
	private readonly IIrisScriptLineService _lineService;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptLanguageFileWriter"/> class.
	/// </summary>
	/// <param name="commandService">The command service that locates sections.</param>
	/// <param name="lineService">The line service that cleans lines before they are matched.</param>
	public IrisScriptLanguageFileWriter(IIrisScriptCommandService commandService, IIrisScriptLineService lineService)
	{
		_commandService = commandService;
		_lineService = lineService;
	}

	/// <summary>
	/// Writes a level name into the first free <c>EMPTY STRING SLOT</c> line, or as a new NG string when the file has no free slot.
	/// </summary>
	/// <param name="documentUri">The language file.</param>
	/// <param name="languageFile">The text of the language file.</param>
	/// <param name="levelName">The level name.</param>
	/// <returns>The edit, or <see langword="null"/> when neither a slot nor an <c>[ExtraNG]</c> section accepts the name.</returns>
	public WorkspaceEdit? AddLevelName(DocumentUri documentUri, ITextSnapshot languageFile, string levelName)
	{
		TextEdit? slotEdit = StockLevelNameWriter.CreateStringSlotEdit(languageFile, levelName);

		return slotEdit is not null ? SnapshotEdits.ToWorkspaceEdit(documentUri, slotEdit) : AddNgString(documentUri, languageFile, levelName);
	}

	/// <summary>
	/// Appends a numbered NG string at the end of the <c>[ExtraNG]</c> section, one index after the last numbered line.
	/// </summary>
	/// <param name="documentUri">The language file.</param>
	/// <param name="languageFile">The text of the language file.</param>
	/// <param name="ngString">The NG string.</param>
	/// <returns>
	/// The edit, or <see langword="null"/> when the file has no <c>[ExtraNG]</c> section or the string is already defined.
	/// </returns>
	public WorkspaceEdit? AddNgString(DocumentUri documentUri, ITextSnapshot languageFile, string ngString)
	{
		if (_commandService.FindDocumentLineOfSection(languageFile, "ExtraNG") is not { } sectionLineNumber)
			return null;

		if (IsNgStringDefined(languageFile, sectionLineNumber, ngString))
			return null;

		for (int lineNumber = languageFile.LineCount; lineNumber >= sectionLineNumber; lineNumber--)
		{
			ITextLine line = languageFile.GetLineByNumber(lineNumber);
			Match numberedLine = s_numberedLineRegex.Match(languageFile.GetText(line.Offset, line.Length));

			if (numberedLine.Success)
				return CreateNgStringEdit(documentUri, languageFile, line, int.Parse(numberedLine.Groups[1].Value) + 1, ngString);

			if (lineNumber == sectionLineNumber)
				return CreateNgStringEdit(documentUri, languageFile, line, 0, ngString);
		}

		return null;
	}

	/// <summary>
	/// Renames a string in the language file. Only the first line that holds the old name changes.
	/// </summary>
	/// <param name="documentUri">The language file.</param>
	/// <param name="languageFile">The text of the language file.</param>
	/// <param name="oldName">The current string.</param>
	/// <param name="newName">The new string.</param>
	/// <returns>The edit, or <see langword="null"/> when no line holds <paramref name="oldName"/>.</returns>
	public WorkspaceEdit? RenameLanguageString(DocumentUri documentUri, ITextSnapshot languageFile, string oldName, string newName)
	{
		TextEdit? edit = SnapshotEdits.ReplaceFirstMatchingLine(languageFile, lineText =>
		{
			string cleanString = _lineService.RemoveComments(_lineService.RemoveNGStringIndex(lineText)).Trim();

			return cleanString == oldName ? IrisScriptCodeValue.Replace(lineText, oldName, newName) : null;
		});

		return SnapshotEdits.ToWorkspaceEdit(documentUri, edit);
	}

	/// <summary>
	/// Takes a level name out of the language file. The line of an NG string has its index in it, so it is deleted; every other string is read by its position, so its line becomes a free
	/// <c>EMPTY STRING SLOT</c>. Only the first line that holds the name changes.
	/// </summary>
	/// <param name="documentUri">The language file.</param>
	/// <param name="languageFile">The text of the language file.</param>
	/// <param name="levelName">The level name.</param>
	/// <returns>The edit, or <see langword="null"/> when no line holds the name.</returns>
	public WorkspaceEdit? RemoveLevelName(DocumentUri documentUri, ITextSnapshot languageFile, string levelName)
	{
		foreach (ITextLine line in languageFile.Lines)
		{
			string lineText = languageFile.GetText(line.Offset, line.Length);

			if (_lineService.RemoveComments(_lineService.RemoveNGStringIndex(lineText)).Trim() != levelName)
				continue;

			return s_numberedLineRegex.IsMatch(lineText.TrimStart())
				? SnapshotEdits.ToWorkspaceEdit(documentUri, SnapshotEdits.DeleteLines(languageFile, line.LineNumber, line.LineNumber))
				: RenameLanguageString(documentUri, languageFile, levelName, StockLevelNameWriter.CreateFreeSlot(languageFile));
		}

		return null;
	}

	private static WorkspaceEdit CreateNgStringEdit(DocumentUri documentUri, ITextSnapshot languageFile, ITextLine line, int index, string ngString)
	{
		string text = $"{Environment.NewLine}{index}: {ngString}";
		TextEdit edit = SnapshotEdits.Insert(languageFile, line.Offset + line.Length, text);

		return new WorkspaceEdit([new TextDocumentEdit(documentUri, [edit])]);
	}

	// The scan stops one line short of the end of the file, as earlier TombIDE releases did; the last line is not compared.
	// TODO: compare the last line too, and change the pinning test
	// (AddNgString_StringOnTheLastLine_IsAddedAgain) with the fix.
	private static bool IsNgStringDefined(ITextSnapshot languageFile, int sectionLineNumber, string ngString)
	{
		var definedRegex = new Regex($@"^\d+:\s*{Regex.Escape(ngString)}\s*(;.*)?$");

		for (int lineNumber = sectionLineNumber + 1; lineNumber < languageFile.LineCount; lineNumber++)
		{
			ITextLine line = languageFile.GetLineByNumber(lineNumber);

			if (definedRegex.IsMatch(languageFile.GetText(line.Offset, line.Length)))
				return true;
		}

		return false;
	}
}
