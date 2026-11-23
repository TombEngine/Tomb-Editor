using Nickelony.Toolkit.Commands.Surface;
using System;
using System.Collections.Generic;
using System.Windows.Controls;
using TombLib.Workbench.Wpf.Surfaces;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// Gives the panes the command surface of the window: a pane that wants a toolbar or a context menu of catalog commands asks here (plan T29).
/// </summary>
/// <remarks>
/// The window attaches its emitter when it is built, before any pane is created, so a pane that is created later finds it. A pane created before that gets
/// <see langword="null"/> and shows no toolbar.
/// </remarks>
internal sealed class StudioSurfaceHost
{
	private WorkbenchSurfaceEmitter? _emitter;

	/// <summary>
	/// Gets a value indicating whether the window has attached its surface.
	/// </summary>
	public bool IsAttached => _emitter is not null;

	/// <summary>
	/// Attaches the emitter of the window.
	/// </summary>
	/// <param name="emitter">The emitter.</param>
	public void Attach(WorkbenchSurfaceEmitter emitter)
		=> _emitter = emitter;

	/// <summary>
	/// Creates a toolbar of the commands that name it in their toolbar placement.
	/// </summary>
	/// <param name="name">The name of the toolbar.</param>
	/// <returns>The toolbar, or <see langword="null"/> before the window was built.</returns>
	public ToolBar? CreateToolbar(string name)
		=> _emitter?.CreateToolbar(name);

	/// <summary>
	/// Creates a context menu of commands.
	/// </summary>
	/// <param name="getEntries">Returns the entries each time the menu opens.</param>
	/// <returns>The menu, or <see langword="null"/> before the window was built.</returns>
	public ContextMenu? CreateContextMenu(Func<IReadOnlyList<ContextMenuEntry>> getEntries)
		=> _emitter?.CreateContextMenu(getEntries);
}
