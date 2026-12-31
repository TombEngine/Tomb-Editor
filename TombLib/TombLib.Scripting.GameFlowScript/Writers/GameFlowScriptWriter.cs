using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.Text.RegularExpressions;
using TombLib.Scripting.Editing;
using TombLib.Scripting.GameFlowScript.Resources;

namespace TombLib.Scripting.GameFlowScript.Writers;

/// <summary>
/// Produces the edits that level automation makes to GameFlow files: renaming and removing a level in the script, and naming a level in the
/// language file. Every method reads a snapshot and returns a workspace edit that the host applies in one undo step;
/// <see langword="null"/> means there is nothing to change.
/// </summary>
/// <remarks>
/// GameFlow has no NG-string mechanism, so a level name goes into the shared stock string slot of the language file, as for
/// IrisScript, and is never appended as a new numbered string.
/// </remarks>
public sealed class GameFlowScriptWriter
{
	private static readonly Regex s_levelPropertyRegex = new(GameFlowPatterns.LevelProperty, RegexOptions.IgnoreCase);

	private static readonly Regex s_sectionRegex = new(GameFlowPatterns.Sections, RegexOptions.IgnoreCase);
	private static readonly Regex s_endRegex = new(@"^\s*END:", RegexOptions.IgnoreCase);

	private static readonly CommentSyntax s_commentSyntax = new("//", null, StringLiteralStyles.DoubleQuoted | StringLiteralStyles.TripleDoubleQuoted);

	/// <summary>
	/// Renames a level in its <c>LEVEL:</c> line. Only the first line with that name changes.
	/// </summary>
	/// <param name="documentUri">The script file.</param>
	/// <param name="script">The text of the script.</param>
	/// <param name="oldName">The current level name.</param>
	/// <param name="newName">The new level name.</param>
	/// <returns>The edit, or <see langword="null"/> when no <c>LEVEL:</c> line holds <paramref name="oldName"/>.</returns>
	public WorkspaceEdit? RenameLevelScript(DocumentUri documentUri, ITextSnapshot script, string oldName, string newName)
	{
		TextEdit? edit = SnapshotEdits.RenameFirstMatchingLine(
			script,
			s_levelPropertyRegex,
			lineText => s_levelPropertyRegex.Replace(CommentOperations.RemoveComments(lineText, s_commentSyntax), string.Empty).Trim(),
			oldName,
			newName);

		return SnapshotEdits.ToWorkspaceEdit(documentUri, edit);
	}

	/// <summary>
	/// Removes the block of a level: from its <c>LEVEL:</c> line to the <c>END:</c> that closes it. Nothing is removed when several blocks have the name, because the name does not tell which of them is meant.
	/// </summary>
	/// <param name="documentUri">The script file.</param>
	/// <param name="script">The text of the script.</param>
	/// <param name="levelName">The level name.</param>
	/// <returns>The edit, or <see langword="null"/> when no <c>LEVEL:</c> line or more than one holds the name, or its block has no end of its own.</returns>
	public WorkspaceEdit? RemoveLevelBlock(DocumentUri documentUri, ITextSnapshot script, string levelName)
	{
		int? first = null;
		int? last = null;

		foreach (ITextLine line in script.Lines)
		{
			string lineText = CommentOperations.RemoveComments(script.GetText(line.Offset, line.Length), s_commentSyntax);

			if (s_levelPropertyRegex.IsMatch(lineText) && s_levelPropertyRegex.Replace(lineText, string.Empty).Trim() == levelName)
			{
				if (first is not null)
					return null;

				first = line.LineNumber;
			}
			else if (first is not null && last is null)
			{
				if (s_endRegex.IsMatch(lineText))
					last = line.LineNumber;

				// The next block starts and this one was never closed: where it ends is not known.
				else if (s_sectionRegex.IsMatch(lineText))
					return null;
			}
		}

		return first is { } start && last is { } end ? SnapshotEdits.ToWorkspaceEdit(documentUri, SnapshotEdits.DeleteBlock(script, start, end)) : null;
	}

	/// <summary>
	/// Renames a string of the language file. Only the first line that holds the old string changes.
	/// </summary>
	/// <param name="documentUri">The language file.</param>
	/// <param name="languageFile">The text of the language file.</param>
	/// <param name="oldName">The current string.</param>
	/// <param name="newName">The new string.</param>
	/// <returns>The edit, or <see langword="null"/> when no line holds <paramref name="oldName"/>.</returns>
	public WorkspaceEdit? RenameLanguageString(DocumentUri documentUri, ITextSnapshot languageFile, string oldName, string newName)
	{
		TextEdit? edit = SnapshotEdits.ReplaceFirstMatchingLine(languageFile, lineText => lineText.Trim() == oldName ? lineText.Replace(oldName, newName) : null);

		return SnapshotEdits.ToWorkspaceEdit(documentUri, edit);
	}

	/// <summary>
	/// Writes a level name into the first free <c>EMPTY STRING SLOT</c> line of the language file.
	/// </summary>
	/// <param name="documentUri">The language file.</param>
	/// <param name="languageFile">The text of the language file.</param>
	/// <param name="levelName">The level name.</param>
	/// <returns>The edit, or <see langword="null"/> when the file has no free slot.</returns>
	public WorkspaceEdit? AddLevelName(DocumentUri documentUri, ITextSnapshot languageFile, string levelName)
		=> SnapshotEdits.ToWorkspaceEdit(documentUri, StockLevelNameWriter.CreateStringSlotEdit(languageFile, levelName));
}
