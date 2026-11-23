using System.Windows;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Features.Output;

/// <summary>
/// Puts the compiler output into the Compiler Output pane.
/// </summary>
internal sealed class OutputPaneContributor(OutputViewModel viewModel) : IStudioPaneContributor
{
	/// <inheritdoc/>
	public string PaneId => StudioPaneIds.Output;

	/// <inheritdoc/>
	public UIElement CreateContent()
		=> new OutputView(viewModel);
}
