using Nickelony.CodeKit.Documents.Views.Docking;
using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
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
	/// Gets the side of the dock the pane first appears on: the edge it stands on when it has no anchor or its anchor is not in the layout. A pane
	/// without an anchor joins the other panes of that edge as a tab.
	/// </summary>
	public DockedPanelSide Side { get; init; } = DockedPanelSide.Bottom;

	/// <summary>
	/// Gets the id of the pane this one first appears beside (a pane of the studio or one of another module), or <see langword="null"/> for none. The
	/// anchor may sit in any arrangement the user made, including a group of panes. The saved arrangement of a layout that already names the pane
	/// wins over this.
	/// </summary>
	public string? AnchorId { get; init; }

	/// <summary>
	/// Gets where the pane stands next to its <see cref="AnchorId"/>. It changes nothing while there is no anchor.
	/// </summary>
	public DockedPanelRelationKind Relation { get; init; } = DockedPanelRelationKind.Below;

	/// <summary>
	/// Gets the width or the height of the pane when it first appears, in device independent pixels.
	/// </summary>
	public double Size { get; init; } = 220.0;
}
