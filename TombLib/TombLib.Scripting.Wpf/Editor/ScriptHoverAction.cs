namespace TombLib.Scripting.Wpf.Editor;

/// <summary>
/// An action that the hover card offers for the item under the pointer, next to the keyboard command that does the same for the caret.
/// </summary>
public enum ScriptHoverAction
{
	/// <summary>
	/// Goes to the definition of the item.
	/// </summary>
	GoToDefinition,

	/// <summary>
	/// Lists the references to the item.
	/// </summary>
	FindReferences
}
