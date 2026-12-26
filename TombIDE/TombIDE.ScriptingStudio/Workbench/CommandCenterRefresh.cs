using System;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Palette;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// Keeps the command center in step with the key bindings: the box reads its hint and its tooltip again when a key is rebound. The key bindings live as long as the application
/// and a project scope is shorter, so the window disposes this object, and the box and the window can be collected.
/// </summary>
internal sealed class CommandCenterRefresh : IDisposable
{
	private readonly WorkbenchKeyBindings _keys;
	private readonly CommandCenterBox _box;

	/// <summary>
	/// Initializes a new instance of the <see cref="CommandCenterRefresh"/> class.
	/// </summary>
	/// <param name="keys">The key bindings.</param>
	/// <param name="box">The command center box.</param>
	public CommandCenterRefresh(WorkbenchKeyBindings keys, CommandCenterBox box)
	{
		_keys = keys;
		_box = box;

		keys.BindingsChanged += HandleBindingsChanged;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _keys.BindingsChanged -= HandleBindingsChanged;

	private void HandleBindingsChanged(object? sender, BindingsChangedEventArgs e)
		=> _box.Refresh();
}
