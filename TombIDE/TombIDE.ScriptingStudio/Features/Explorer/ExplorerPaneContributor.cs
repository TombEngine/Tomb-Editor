using System.Windows;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// Puts the File Explorer into its pane.
/// </summary>
internal sealed class ExplorerPaneContributor(ExplorerViewModel viewModel, StudioSurfaceHost surfaces) : IStudioPaneContributor
{
	/// <inheritdoc/>
	public string PaneId => StudioPaneIds.Explorer;

	/// <inheritdoc/>
	public UIElement CreateContent()
		=> new ExplorerView(viewModel, surfaces);
}
