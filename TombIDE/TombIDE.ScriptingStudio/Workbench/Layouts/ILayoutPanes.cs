using System;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// Brings panes with a rule of their own through the capture and the restore of a layout.
/// </summary>
internal interface ILayoutPanes
{
	/// <summary>
	/// Adds to the text of the dock what the next restore needs to know.
	/// </summary>
	/// <param name="captured">The text that the dock wrote.</param>
	/// <returns>The text to keep.</returns>
	string Mark(string captured);

	/// <summary>
	/// Restores a text.
	/// </summary>
	/// <param name="text">The text that was kept.</param>
	/// <param name="restore">Restores a text in the dock.</param>
	void Restore(string text, Action<string> restore);
}
