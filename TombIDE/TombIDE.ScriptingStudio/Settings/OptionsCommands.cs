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
			.WithMenuPlacement("Options")
			.WithIcon("General/options");
	}
}
