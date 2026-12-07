namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// Where the keys of a command work, as the Where column of the shortcut table shows it.
/// </summary>
public enum ShortcutPlace
{
	/// <summary>Anywhere in the Scripting Studio.</summary>
	Studio,

	/// <summary>Only while a script editor has the keyboard focus.</summary>
	ScriptEditor
}
