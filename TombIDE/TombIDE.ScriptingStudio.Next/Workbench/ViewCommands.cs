using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The commands of the View menu that belong to the window itself: the toolbar row.
/// </summary>
/// <remarks>
/// A slice that lives for one opened project registers with <see cref="CommandHost.Register(string, IEnumerable{CommandDescriptor})"/> when its scope
/// starts and disposes the handle with the scope (plan 2.5), so it is a startup step and not an <c>ICommandContributor</c>. The step runs before the
/// window is built, so the menu is made from a complete catalog.
/// </remarks>
internal sealed class ViewCommands(CommandHost host, ISettings settings) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;
	private IDisposable? _toolbarSubscription;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.view", CreateCommands());

		// The check of the menu item follows the setting, whoever changed it.
		_toolbarSubscription = settings.Subscribe(StudioSettings.WorkbenchToolbarVisible, _ => host.RaiseStateChanged(StudioCommandIds.ViewToolbar));

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_toolbarSubscription?.Dispose();
		_registration?.Dispose();
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewToolbar, CommandKind.Action, ToggleToolbarAsync)
			.WithMenuPlacement("View")
			.WithChecked(() => settings.Get(StudioSettings.WorkbenchToolbarVisible));
	}

	private async Task ToggleToolbarAsync(CommandContext context, CancellationToken cancellationToken)
	{
		bool visible = settings.Get(StudioSettings.WorkbenchToolbarVisible);

		_ = await settings.SetAsync(StudioSettings.WorkbenchToolbarVisible, !visible, SettingScopes.User, cancellationToken).ConfigureAwait(true);
	}
}
