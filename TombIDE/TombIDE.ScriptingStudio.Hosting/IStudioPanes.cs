using System;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The panes of extensions in the dock of the studio. The host shows and hides them by the id that the program knows them by. It belongs to the UI thread.
/// </summary>
public interface IStudioPanes
{
	/// <summary>
	/// Raised when a pane may have been shown or hidden, also by the user or by another layout.
	/// </summary>
	event EventHandler? Changed;

	/// <summary>
	/// Tells whether a pane is shown, also as a tab behind another one.
	/// </summary>
	/// <param name="id">The id of the pane.</param>
	/// <returns><see langword="true"/> when it is shown.</returns>
	bool IsShown(string id);

	/// <summary>
	/// Shows a pane and makes it the selected tab of its group. The keyboard focus stays where it is.
	/// </summary>
	/// <param name="id">The id of the pane.</param>
	void Show(string id);

	/// <summary>
	/// Hides a pane, which keeps its place.
	/// </summary>
	/// <param name="id">The id of the pane.</param>
	void Hide(string id);
}
