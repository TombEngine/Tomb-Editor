using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The commands of the View menu that belong to the window itself: the toolbar row.
/// </summary>
/// <remarks>
/// A slice that lives for one opened project registers with <see cref="CommandHost.Register(string, IEnumerable{CommandDescriptor})"/> when its scope
/// starts and disposes the handle with the scope (plan 2.5), so it is a startup step and not an <c>ICommandContributor</c>. The step runs before the
/// window is built, so the menu is made from a complete catalog.
/// </remarks>
internal sealed class ViewCommands(CommandHost host, ISettings settings, DocumentSession documents, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;
	private IDisposable? _toolbarSubscription;
	private IDisposable? _statusBarSubscription;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.view", CreateCommands());

		// The check of the menu item follows the setting, whoever changed it.
		_toolbarSubscription = settings.Subscribe(StudioSettings.WorkbenchToolbarVisible, _ => host.RaiseCommandStateChanged(StudioCommandIds.ViewToolbar));

		_statusBarSubscription = settings.Subscribe(StudioSettings.WorkbenchStatusBarVisible, _ => host.RaiseCommandStateChanged(StudioCommandIds.ViewStatusBar));

		documents.ActiveViewChanged += HandleActiveViewChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		documents.ActiveViewChanged -= HandleActiveViewChanged;
		_toolbarSubscription?.Dispose();
		_statusBarSubscription?.Dispose();
		_registration?.Dispose();
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
	{
		host.RaiseCommandStateChanged(StudioCommandIds.ViewZoomIn);
		host.RaiseCommandStateChanged(StudioCommandIds.ViewZoomOut);
		host.RaiseCommandStateChanged(StudioCommandIds.ViewZoomReset);
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewToolbar, CommandKind.Action, ToggleToolbarAsync)
			.WithMenuPlacement("View")
			.WithChecked(() => settings.Get(StudioSettings.WorkbenchToolbarVisible));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewStatusBar, CommandKind.Action, ToggleStatusBarAsync)
			.WithMenuPlacement("View")
			.WithChecked(() => settings.Get(StudioSettings.WorkbenchStatusBarVisible));

		// The zoom of the active editor (the status bar shows it and resets it; Ctrl+wheel zooms too).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewZoomIn, CommandKind.Action, (_, _) => Zoom(static view => view.ZoomIn()))
			.WithMenuPlacement("View")
			.WithAvailability(NoEditorReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewZoomOut, CommandKind.Action, (_, _) => Zoom(static view => view.ZoomOut()))
			.WithMenuPlacement("View")
			.WithAvailability(NoEditorReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.ViewZoomReset, CommandKind.Action, (_, _) => Zoom(static view => view.ResetZoom()))
			.WithMenuPlacement("View")
			.WithAvailability(NoEditorReason);
	}

	private Task Zoom(Action<TombLib.Scripting.Wpf.Editor.ScriptEditorView> zoom)
	{
		if (documents.ActiveView is { } view)
			zoom(view);

		return Task.CompletedTask;
	}

	private string? NoEditorReason()
		=> documents.ActiveView is null ? localization["~TombIDE.Edit.NoEditor"] : null;

	private async Task ToggleStatusBarAsync(CommandContext context, CancellationToken cancellationToken)
	{
		bool visible = settings.Get(StudioSettings.WorkbenchStatusBarVisible);

		_ = await settings.SetAsync(StudioSettings.WorkbenchStatusBarVisible, !visible, SettingScopes.User, cancellationToken).ConfigureAwait(true);
	}

	private async Task ToggleToolbarAsync(CommandContext context, CancellationToken cancellationToken)
	{
		bool visible = settings.Get(StudioSettings.WorkbenchToolbarVisible);

		_ = await settings.SetAsync(StudioSettings.WorkbenchToolbarVisible, !visible, SettingScopes.User, cancellationToken).ConfigureAwait(true);
	}
}
