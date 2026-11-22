namespace TombLib.Scripting.Wpf.Editor;

/// <summary>
/// The user-visible texts that the editor host creates itself. The application fills them from its localization service;
/// the defaults are English.
/// </summary>
/// <remarks>
/// The texts of the CodeKit controls that the host only places (the find bar) are set by the application on those
/// controls (<see cref="ScriptEditorView.FindBar"/>).
/// </remarks>
public sealed record ScriptEditorLabels
{
	/// <summary>
	/// Gets the text of the row that a diagnostic popup shows when the diagnostic has quick fixes.
	/// </summary>
	public string QuickFix { get; init; } = "Quick Fix...";
}
