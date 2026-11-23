using System.Windows;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Puts the Script Catalog into its pane.
/// </summary>
internal sealed class ScriptCatalogPaneContributor(ScriptCatalogViewModel viewModel) : IStudioPaneContributor
{
	/// <inheritdoc/>
	public string PaneId => StudioPaneIds.ScriptCatalog;

	/// <inheritdoc/>
	public UIElement CreateContent()
		=> new ScriptCatalogView(viewModel);
}
