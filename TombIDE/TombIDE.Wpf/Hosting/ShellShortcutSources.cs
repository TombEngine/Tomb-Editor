using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Shortcuts;
using TombLib.Workbench.Keys;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The shortcut sources of TombIDE (F47), the same for Help > Keyboard Shortcuts and for the keyboard page of the Studio's Options window: the keys of the shell.
/// </summary>
public sealed class ShellShortcutSources : IShortcutSourceProvider
{
	private readonly Func<WorkbenchKeyBindingsFactory> _shellKeys;
	private readonly Func<ShellCommandCatalog> _commands;

	/// <summary>
	/// Initializes a new instance of the <see cref="ShellShortcutSources"/> class.
	/// </summary>
	/// <param name="shellKeys">Gets the key bindings of the shell.</param>
	/// <param name="commands">Gets the commands of the shell.</param>
	/// <remarks>Both are read when the table opens: the shell, whose commands the key bindings declare, opens the table itself, so it cannot be a dependency of this object.</remarks>
	public ShellShortcutSources(Func<WorkbenchKeyBindingsFactory> shellKeys, Func<ShellCommandCatalog> commands)
	{
		_shellKeys = shellKeys;
		_commands = commands;
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<IShortcutSource>> GetSourcesAsync(CancellationToken cancellationToken)
	{
		WorkbenchKeyBindings shell = await _shellKeys().GetAsync(cancellationToken).ConfigureAwait(true);

		return [ShellShortcutSource.Create(shell, _commands())];
	}
}
