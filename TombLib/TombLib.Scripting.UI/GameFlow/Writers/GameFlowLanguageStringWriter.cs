using TombLib.Scripting.Editing;
using TombLib.Scripting.UI.Bases;

namespace TombLib.Scripting.UI.GameFlowScript.Writers;

/// <summary>
/// Writes GameFlow language string entries into an open editor.
/// </summary>
/// <remarks>
/// GameFlow has no NG-string mechanism, so level names are written into the shared stock
/// language slot used by ClassicScript rather than appending a new numbered string.
/// </remarks>
public sealed class GameFlowLanguageStringWriter
{
	/// <summary>
	/// Writes a new level name string for the given level name.
	/// </summary>
	/// <param name="textEditor">The editor to write into.</param>
	/// <param name="levelName">The level name to write.</param>
	public void WriteNewLevelNameString(TextEditorBase textEditor, string levelName)
		=> textEditor.TryReplaceFirstMatchingLine(lineText => StockLevelNameWriter.GetStringSlotReplacement(lineText, levelName), scrollToLine: false);
}
