using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// The View > Layout menu (modelled on Tomb Editor's): one entry for each named layout, then Reset Layout, Save Layout As and Delete Layout.
/// </summary>
/// <remarks>
/// <para>
/// The built-in layouts have fixed command ids; the layouts of the user are <c>view.layout.user.&lt;n&gt;</c> by their place in the list, so the
/// commands are made again whenever the list changes, and the menu follows the catalog. Switching is a command that takes no argument, as every
/// menu command does. Save and Delete ask a question, so they are interactive and the agent bridge never offers them.
/// </para>
/// </remarks>
internal sealed class LayoutCommands(CommandHost host, StudioLayoutService service, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private const string MenuPath = "View/Layout";

	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		Register();

		service.Layouts.Changed += HandleLayoutsChanged;
		service.Changed += HandleStateChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		service.Layouts.Changed -= HandleLayoutsChanged;
		service.Changed -= HandleStateChanged;
		_registration?.Dispose();
	}

	private void HandleLayoutsChanged(object? sender, EventArgs e)
	{
		// The list of names may have changed, so the commands are made again (the checked layout moves with them).
		_registration?.Dispose();
		Register();
	}

	private void HandleStateChanged(object? sender, EventArgs e)
		=> host.RaiseCommandStateChanged();

	private void Register()
		=> _registration = host.Register("studio.layouts", CreateCommands());

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		foreach (string name in StudioLayoutPresets.BuiltInNames)
			yield return CreateSwitch(name.ToLowerInvariant() is "classic" ? StudioCommandIds.ViewLayoutClassic : StudioCommandIds.ViewLayoutDefault, name, beginsGroup: false);

		int index = 0;

		foreach (string name in service.Layouts.UserNames)
			yield return CreateSwitch($"{StudioCommandIds.ViewLayoutUserPrefix}{++index}", name, beginsGroup: index == 1);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewLayoutReset, CommandKind.Action, (_, _) => Run(service.Reset))
			.WithMenuPlacement(MenuPath, beginsGroup: true)
			.WithIcon("General/undo")
			.WithAvailability(NotReadyReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewLayoutSave, CommandKind.Interactive, async (_, cancellationToken) => await service.SaveAsAsync(cancellationToken).ConfigureAwait(true))
			.WithMenuPlacement(MenuPath)
			.WithIcon("General/Save")
			.WithAvailability(NotReadyReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewLayoutDelete, CommandKind.Interactive, async (_, cancellationToken) => await service.DeleteActiveAsync(cancellationToken).ConfigureAwait(true))
			.WithMenuPlacement(MenuPath)
			.WithIcon("General/trash")
			.WithAvailability(() => NotReadyReason() ?? (StudioLayoutPresets.IsBuiltIn(service.ActiveName) ? localization["~TombIDE.Layouts.BuiltInUndeletable"] : null));
	}

	private CommandDescriptor CreateSwitch(string id, string name, bool beginsGroup)
		=> CommandDescriptor
			.CreateWithoutResult(id, CommandKind.Action, (_, _) => Run(() => service.Switch(name)))
			.WithTitle(DisplayName(name))
			.WithMenuPlacement(MenuPath, beginsGroup)
			.WithChecked(() => string.Equals(service.ActiveName, name, StringComparison.OrdinalIgnoreCase))
			.WithAvailability(NotReadyReason);

	// The built-in layouts are shown by their translated names; a layout of the user is shown as the user named it.
	private string DisplayName(string name)
		=> StudioLayoutPresets.IsBuiltIn(name) ? localization["~TombIDE.Layouts." + name] : name;

	private string? NotReadyReason()
		=> service.IsAttached ? null : localization["~TombIDE.Layouts.NotReady"];

	private static Task Run(Func<bool> action)
	{
		_ = action();

		return Task.CompletedTask;
	}
}
