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

	/// <summary>
	/// Gets the text of the link of the hover card that goes to the definition of the hovered item.
	/// </summary>
	public string GoToDefinition { get; init; } = "Go to Definition";

	/// <summary>
	/// Gets the text of the link of the hover card that lists the references to the hovered item.
	/// </summary>
	public string FindReferences { get; init; } = "Find References";

	/// <summary>
	/// Gets the question that asks whether to clear every bookmark of the document.
	/// </summary>
	public string ClearBookmarksPrompt { get; init; } = "Are you sure you want to clear all bookmarks from the current document?";

	/// <summary>
	/// Gets the title of the box that asks whether to clear every bookmark of the document.
	/// </summary>
	public string ClearBookmarksCaption { get; init; } = "Clear Bookmarks";
}
