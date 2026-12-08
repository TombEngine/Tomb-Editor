using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The commands that open the Options window: Text Editor Settings (File > Preferences; WinForms, parity inventory 1a) and Keyboard Shortcuts (Help).
/// </summary>
/// <remarks>
/// <para>
/// The command opens the Options window (<see cref="OptionsService"/>), which is generated from the settings registry (plan T43). It takes no key by default in the editor
/// scope; Ctrl+Comma, the key of VS Code and Visual Studio, opens it from anywhere in the studio.
/// </para>
/// <para>
/// Keyboard Shortcuts opens the window on the page of the shortcut table (F47). Every host has the command, a studio that the shell of TombIDE hosts included, so the Help menu of the studio never
/// opens another window. The Command Center of the shell leaves this command out of its one list of commands, because the shell's own Keyboard Shortcuts opens the same table and the list shows
/// the name once.
/// </para>
/// </remarks>
internal sealed class OptionsCommands(CommandHost host, OptionsService options) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.options", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _registration?.Dispose();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.OptionsOpen, CommandKind.Interactive, (_, cancellationToken) => options.ShowAsync(cancellationToken))
			.WithIcon("General/options");

		// The Help menu and the palette of the studio reach the table in every host: it opens the Options window of the studio on the page of the shortcuts, so a studio on the shell never opens another window.
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.OptionsKeyboardShortcuts, CommandKind.Interactive, (_, cancellationToken) => options.ShowAsync(cancellationToken, KeyboardOptionsPage.PageId))
			.WithIcon("General/keyboard");
	}
}
