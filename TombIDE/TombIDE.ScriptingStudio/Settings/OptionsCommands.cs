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
/// The Options menu: Text Editor Settings (WinForms, parity inventory 1a).
/// </summary>
/// <remarks>
/// <para>
/// The command opens the Options window (<see cref="OptionsService"/>), which is generated from the settings registry (plan T43). It takes no key by default in the editor
/// scope; Ctrl+Comma, the key of VS Code and Visual Studio, opens it from anywhere in the studio.
/// </para>
/// <para>
/// A studio that stands alone also has Keyboard Shortcuts, which opens the window on the shortcut table (F47). A studio that the shell of TombIDE hosts has none: the shell's Keyboard Shortcuts
/// opens the same table, and two commands of one name would stand side by side in the one Command Center.
/// </para>
/// </remarks>
internal sealed class OptionsCommands(CommandHost host, OptionsService options, StudioShellHosting hosting) : IStudioStartupStep, IDisposable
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
			.WithMenuPlacement("Options")
			.WithIcon("General/options");

		if (!hosting.IsShellHosted)
			yield return CommandDescriptor.CreateWithoutResult(StudioCommandIds.OptionsKeyboardShortcuts, CommandKind.Interactive, (_, cancellationToken) => options.ShowAsync(cancellationToken, KeyboardOptionsPage.PageId));
	}
}
