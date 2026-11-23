using Nickelony.CodeKit.Documents.Views.Docking;
using System;
using System.Windows;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// A pane that a language module adds to the dock (phase 5 review #8), next to the fixed panes of the studio.
/// </summary>
/// <param name="Id">The id of the pane: unique in the dock, and stable, because the saved arrangement names it.</param>
/// <param name="Title">The title of the pane, already localized.</param>
/// <param name="CreateContent">Creates the view of the pane, once, when the pane is added.</param>
public sealed record StudioPaneDefinition(string Id, string Title, Func<UIElement> CreateContent)
{
	/// <summary>
	/// Gets the side of the dock the pane first appears on. A module pane is placed by side only, never beside another pane: placing a pane beside an
	/// anchor that the user has docked in a group deletes both panels until the docking library fixes it (CodeKit preview.64).
	/// </summary>
	public DockedPanelSide Side { get; init; } = DockedPanelSide.Bottom;

	/// <summary>
	/// Gets the width or the height of the pane when it first appears, in device independent pixels.
	/// </summary>
	public double Size { get; init; } = 220.0;
}
