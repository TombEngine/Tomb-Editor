using System.Windows;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Features.References;

/// <summary>
/// Puts the references into their pane.
/// </summary>
internal sealed class ReferencesPaneContributor(ReferencesViewModel viewModel) : IStudioPaneContributor
{
	/// <inheritdoc/>
	public string PaneId => StudioPaneIds.References;

	/// <inheritdoc/>
	public UIElement CreateContent()
		=> new ReferencesView(viewModel);
}
