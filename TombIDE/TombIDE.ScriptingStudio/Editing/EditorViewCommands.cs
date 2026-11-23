using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The toggles of the View menu for the look of the editors (owner feedback 2): word wrap, whitespace, indentation guides, the scroll map and the minimap.
/// </summary>
/// <remarks>
/// <para>
/// A toggle writes the setting that the editors follow (<see cref="EditorSettings"/>), into the project file when the project overrides the setting and into the settings of
/// the user otherwise, so the menu item, the Options window and every open editor show the same state. It needs no editor, because it changes a setting. The check of the
/// menu item follows the setting, whoever changed it.
/// </para>
/// <para>
/// A project-scoped startup step. It registers after the commands of the window (<c>ViewCommands</c>), so the items join the View menu that those made and the menus keep
/// their order: the order of the menus is the order of the first registration.
/// </para>
/// </remarks>
internal sealed class EditorViewCommands(CommandHost host, ISettings settings) : IStudioStartupStep, IDisposable
{
	private const string ViewMenu = "View";

	private readonly List<IDisposable> _subscriptions = [];

	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.editorView", CreateCommands());

		Follow(EditorSettings.WordWrap, EditorCommandIds.ViewToggleWordWrap);
		Follow(EditorSettings.VisualSpaces, EditorCommandIds.ViewToggleRenderWhitespace);
		Follow(EditorSettings.VisualTabs, EditorCommandIds.ViewToggleRenderWhitespace);
		Follow(EditorSettings.IndentationGuides, EditorCommandIds.ViewToggleIndentationGuides);
		Follow(EditorSettings.OverviewRuler, EditorCommandIds.ViewToggleScrollMap);
		Follow(EditorSettings.Minimap, EditorCommandIds.ViewToggleMinimap);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		foreach (IDisposable subscription in _subscriptions)
			subscription.Dispose();

		_registration?.Dispose();
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return Toggle(EditorCommandIds.ViewToggleWordWrap, [EditorSettings.WordWrap], beginsGroup: true);
		yield return Toggle(EditorCommandIds.ViewToggleRenderWhitespace, [EditorSettings.VisualSpaces, EditorSettings.VisualTabs]);
		yield return Toggle(EditorCommandIds.ViewToggleIndentationGuides, [EditorSettings.IndentationGuides]);
		yield return Toggle(EditorCommandIds.ViewToggleScrollMap, [EditorSettings.OverviewRuler]);
		yield return Toggle(EditorCommandIds.ViewToggleMinimap, [EditorSettings.Minimap]);
	}

	// A toggle of a view option: on when any of its settings is on, and every one of them takes the new value.
	private CommandDescriptor Toggle(string id, SettingDescriptor<bool>[] descriptors, bool beginsGroup = false)
		=> CommandDescriptor
			.CreateWithoutResult(id, CommandKind.Action, (_, cancellationToken) => ToggleAsync(descriptors, cancellationToken))
			.WithMenuPlacement(ViewMenu, beginsGroup)
			.WithChecked(() => IsOn(descriptors));

	private bool IsOn(SettingDescriptor<bool>[] descriptors)
	{
		foreach (SettingDescriptor<bool> descriptor in descriptors)
		{
			if (settings.Get(descriptor))
				return true;
		}

		return false;
	}

	private async Task ToggleAsync(SettingDescriptor<bool>[] descriptors, CancellationToken cancellationToken)
	{
		bool value = !IsOn(descriptors);

		foreach (SettingDescriptor<bool> descriptor in descriptors)
		{
			// A project that overrides the setting would hide a change of the user, so the change goes where the effective value lives.
			SettingScopes scope = settings.HasProjectScope && settings.IsSet(descriptor, SettingScopes.Project) ? SettingScopes.Project : SettingScopes.User;

			_ = await settings.SetAsync(descriptor, value, scope, cancellationToken).ConfigureAwait(true);
		}
	}

	private void Follow(SettingDescriptor<bool> descriptor, string commandId)
		=> _subscriptions.Add(settings.Subscribe(descriptor, _ => host.RaiseStateChanged(commandId)));
}
