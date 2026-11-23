using Nickelony.CodeKit.Documents.Views.Docking;
using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
using System.Windows;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// Where a pane stands in a built-in layout: on an edge of the editor area, or beside another pane.
/// </summary>
/// <param name="Id">The id of the pane.</param>
/// <param name="Side">The edge the pane stands on when it has no anchor.</param>
/// <param name="Size">The width of a pane on the left or the right, or the height of a pane at the bottom.</param>
/// <param name="AnchorId">The id of the pane this one stands beside, or <see langword="null"/> for none.</param>
/// <param name="Relation">Where the pane stands next to its anchor.</param>
internal sealed record PanePlacement(
	string Id,
	DockedPanelSide Side,
	double Size,
	string? AnchorId = null,
	DockedPanelRelationKind Relation = DockedPanelRelationKind.Below)
{
	/// <summary>
	/// Makes the panel for this placement.
	/// </summary>
	/// <param name="title">The title of the pane.</param>
	/// <param name="content">The content of the pane.</param>
	/// <returns>The panel.</returns>
	public DockedPanel ToPanel(string title, UIElement content)
		=> new()
		{
			Id = Id,
			Title = title,
			Content = content,
			Side = Side,
			Size = Size,
			AnchorId = AnchorId,
			Relation = Relation
		};
}
