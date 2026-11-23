using Nickelony.CodeKit.Documents.Views.Docking;
using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// The docked panes of the studio (plan T15): their ids, titles and where the dock first puts them, and the empty-state view each one shows
/// until the slice that owns it supplies the real content.
/// </summary>
/// <remarks>
/// The first placement is the arrangement of the default layout, so a dock that starts with no saved state looks like it; the layouts
/// (<see cref="Layouts.StudioLayoutPresets"/>) rearrange the same panes by their ids. The title is the string-table key
/// <c>~TombIDE.Panes.&lt;id&gt;.Title</c> and the empty text <c>~TombIDE.Panes.&lt;id&gt;.Empty</c>.
/// </remarks>
internal sealed class StudioPaneCatalog(ILocalizationService localization, IEnumerable<IStudioPaneContributor> contributors)
{
	private readonly IReadOnlyList<IStudioPaneContributor> _contributors = [.. contributors];

	/// <summary>
	/// Creates a panel for every pane, with the content of its contributor or the empty-state placeholder.
	/// </summary>
	/// <returns>The panels, in the order of <see cref="StudioPaneIds.All"/>.</returns>
	public IReadOnlyList<DockedPanel> CreatePanels()
		=> [.. StudioPaneIds.All.Select(CreatePanel)];

	private static (DockedPanelSide Side, double Size, double MinWidth, double MinHeight) PlacementOf(string id)
		=> id switch
		{
			StudioPaneIds.Explorer or StudioPaneIds.Outline or StudioPaneIds.ScriptCatalog => (DockedPanelSide.Right, 320.0, 160.0, 100.0),
			_ => (DockedPanelSide.Bottom, 220.0, 160.0, 100.0)
		};

	private DockedPanel CreatePanel(string id)
	{
		(DockedPanelSide side, double size, double minWidth, double minHeight) = PlacementOf(id);

		UIElement content = _contributors.FirstOrDefault(contributor => contributor.PaneId == id)?.CreateContent()
			?? new PlaceholderPaneView(localization["~TombIDE.Panes." + id + ".Empty"]);

		return new DockedPanel
		{
			Id = id,
			Title = localization["~TombIDE.Panes." + id + ".Title"],
			Content = content,
			Side = side,
			Size = size,
			MinWidth = minWidth,
			MinHeight = minHeight
		};
	}
}
