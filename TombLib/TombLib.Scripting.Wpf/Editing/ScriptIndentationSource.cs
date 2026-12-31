namespace TombLib.Scripting.Wpf.Editing;

/// <summary>
/// Where the indentation of an editor comes from, which the status bar tells in its tooltip.
/// </summary>
public enum ScriptIndentationSource
{
	/// <summary>
	/// The settings of the editor: the text showed no indentation, or detection is off.
	/// </summary>
	Default,

	/// <summary>
	/// What the text shows (the style, the size, or both).
	/// </summary>
	Detected,

	/// <summary>
	/// A <c>.editorconfig</c> file that sets the style or the size.
	/// </summary>
	EditorConfig,

	/// <summary>
	/// A choice of the user, or a conversion the user asked for.
	/// </summary>
	Chosen
}
