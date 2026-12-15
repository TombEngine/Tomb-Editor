using System;
using TombIDE.Presentation.Shell.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The shortcut texts of the shell (<see cref="IShortcutTexts"/>) over the key bindings of the workbench: the shortcut text of a command follows the user's file (<c>ShellKeyBindings.json</c>) and
/// the keyboard layout. Before the key bindings are loaded (the first moments of the start), the defaults of <see cref="ShellShortcuts"/> are what it reports. The shortcut table changes the keys
/// (<see cref="ShellShortcutSource"/>).
/// </summary>
public sealed class WpfShortcutBindings : IShortcutTexts
{
	private WorkbenchKeyBindings? _keys;

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <summary>
	/// Connects the texts to the key bindings once they are loaded.
	/// </summary>
	/// <param name="keys">The key bindings.</param>
	public void Attach(WorkbenchKeyBindings keys)
	{
		_keys = keys;

		keys.BindingsChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);

		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <inheritdoc/>
	public string Get(string commandId)
		=> _keys?.GetDisplayText(commandId) ?? ShellShortcuts.GetDefaultText(commandId);
}
