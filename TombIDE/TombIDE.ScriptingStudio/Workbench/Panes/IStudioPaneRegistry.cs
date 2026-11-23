using System;

namespace TombIDE.ScriptingStudio.Workbench.Panes;

/// <summary>
/// Where a language module adds its panes (phase 5 review #8): the modules activate after the window is built, so a pane registered here is added to the
/// live dock.
/// </summary>
public interface IStudioPaneRegistry
{
	/// <summary>
	/// Adds a pane to the dock, and a <c>view.pane.&lt;id&gt;</c> command that shows and hides it.
	/// </summary>
	/// <param name="pane">The pane.</param>
	/// <returns>The registration; disposing it hides the pane and removes its command (the docking library cannot remove a panel).</returns>
	/// <exception cref="InvalidOperationException">A pane with this id is registered already, or the id belongs to a pane of the studio.</exception>
	IDisposable Register(StudioPaneDefinition pane);
}
