using System.Windows;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// Supplies the content of a docked pane in place of its empty-state placeholder. A slice of the project scope registers one for each
/// pane it owns (phase 7). A module that wants a pane of its own registers a <see cref="StudioPaneDefinition"/> with <see cref="IStudioPaneRegistry"/> instead.
/// </summary>
public interface IStudioPaneContributor
{
	/// <summary>
	/// Gets the id of the pane the content belongs to, one of <see cref="StudioPaneIds"/>.
	/// </summary>
	string PaneId { get; }

	/// <summary>
	/// Creates the content of the pane, once for the dock of the project.
	/// </summary>
	/// <returns>The view of the pane.</returns>
	UIElement CreateContent();
}
