using TombLib.Workbench.Wpf.Extensions.Panels;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// A pane of an extension in the text of a layout.
/// </summary>
/// <param name="MarkedId">The id as it stands in the text.</param>
/// <param name="Title">The title that the pane had.</param>
internal readonly record struct ExtensionPaneName(string MarkedId, string? Title)
{
	/// <summary>Gets the id of the pane.</summary>
	public string Id => ExtensionPanelEntry.RemoveMark(MarkedId);

	/// <summary>Gets a value indicating whether the pane is hidden only because its extension did not run.</summary>
	public bool IsWaiting => Id != MarkedId;
}
