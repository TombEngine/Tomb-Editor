using Nickelony.CodeKit.Documents.Views.Docking;
using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// The docked panes of the studio (plan T15): their ids, titles and where the dock first puts them, and the empty-state view each one shows
/// until the slice that owns it supplies the real content.
/// </summary>
/// <remarks>
/// The first placement is the arrangement of the default layout (<see cref="StudioLayoutPresets.PlacementsOf"/>), so a dock that starts with no
/// saved state looks like it; the layouts rearrange the same panes by their ids. The title is the string-table key
/// <c>~TombIDE.Panes.&lt;id&gt;.Title</c> and the empty text <c>~TombIDE.Panes.&lt;id&gt;.Empty</c>.
/// </remarks>
internal sealed class StudioPaneCatalog(ILocalizationService localization, IEnumerable<IStudioPaneContributor> contributors, ScriptCatalogCapability catalogs)
{
	private const double MinWidth = 160.0;
	private const double MinHeight = 100.0;

	private readonly IReadOnlyList<IStudioPaneContributor> _contributors = [.. contributors];

	/// <summary>
	/// Creates a panel for every pane that the language of the project has, with the content of its contributor or the empty-state placeholder.
	/// </summary>
	/// <remarks>
	/// A language with no Script Catalog is not offered the catalog pane, so the docking presenter, which recreates an offered panel that a restored text lacks, never puts it back.
	/// </remarks>
	/// <returns>The panels, in the order that a pane comes after the pane it stands beside.</returns>
	public IReadOnlyList<DockedPanel> CreatePanels()
		=> [.. StudioLayoutPresets.PlacementsOf(StudioLayoutPresets.DefaultName).Where(IsOffered).Select(CreatePanel)];

	private bool IsOffered(PanePlacement placement)
		=> placement.Id != StudioPaneIds.ScriptCatalog || catalogs.IsAvailable;

	private DockedPanel CreatePanel(PanePlacement placement)
	{
		string id = placement.Id;

		UIElement content = _contributors.FirstOrDefault(contributor => contributor.PaneId == id)?.CreateContent()
			?? new PlaceholderPaneView(localization["~TombIDE.Panes." + id + ".Empty"]);

		return placement.ToPanel(localization["~TombIDE.Panes." + id + ".Title"], content) with { MinWidth = MinWidth, MinHeight = MinHeight };
	}
}
