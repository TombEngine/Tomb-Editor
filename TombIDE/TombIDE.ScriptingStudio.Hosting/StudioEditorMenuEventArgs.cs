using System;
using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// Tells that the menu of a text editor opens, with the entries of the studio in it, so the host can add its own.
/// </summary>
/// <param name="menu">The menu. The studio writes it again each time it opens.</param>
public sealed class StudioEditorMenuEventArgs(ContextMenu menu) : EventArgs
{
	/// <summary>Gets the menu.</summary>
	public ContextMenu Menu { get; } = menu;
}
