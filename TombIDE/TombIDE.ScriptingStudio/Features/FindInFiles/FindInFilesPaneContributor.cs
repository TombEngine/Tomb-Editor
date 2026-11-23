using System.Windows;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Features.FindInFiles;

/// <summary>
/// Puts Find in Files into its pane.
/// </summary>
internal sealed class FindInFilesPaneContributor(FindInFilesViewModel viewModel) : IStudioPaneContributor
{
	/// <inheritdoc/>
	public string PaneId => StudioPaneIds.FindInFiles;

	/// <inheritdoc/>
	public UIElement CreateContent()
		=> new FindInFilesView(viewModel);
}
