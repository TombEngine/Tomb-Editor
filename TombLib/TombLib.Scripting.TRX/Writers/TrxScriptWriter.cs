using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.Editing;

namespace TombLib.Scripting.TRX.Writers;

/// <summary>
/// Produces the edit that level automation makes to a TRX game flow file: renaming a level. The method reads a snapshot and
/// returns a workspace edit that the host applies in one undo step.
/// </summary>
public sealed class TrxScriptWriter
{
	private static readonly CommentSyntax s_commentSyntax = new("//", null, StringLiteralStyles.DoubleQuoted);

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
}
