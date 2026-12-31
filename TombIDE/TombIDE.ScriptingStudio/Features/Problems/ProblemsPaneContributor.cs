using System.Windows;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// Puts the Problems list into the Problems pane.
/// </summary>
internal sealed class ProblemsPaneContributor(ProblemsViewModel viewModel) : IStudioPaneContributor
{
	/// <inheritdoc/>
	public string PaneId => StudioPaneIds.Problems;

	/// <inheritdoc/>
	public UIElement CreateContent()
		=> new ProblemsView(viewModel);
}
