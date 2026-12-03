using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The toggles of the View menu for the look of the editors (owner feedback 2): word wrap, whitespace, indentation guides, the scroll map and the minimap.
/// </summary>
/// <remarks>
/// <para>
/// A toggle writes the setting that the editors follow (<see cref="EditorSettings"/>), into the project file when the project overrides the setting and into the settings of
/// the user otherwise, so the menu item, the Options window and every open editor show the same state. This is the scope where the value is defined, as in VS Code: a project
/// that sets the value would hide a change of the user, so the toggle changes the project file, which a team may share. It needs no editor, because it changes a setting.
/// The check of the menu item follows the setting, whoever changed it.
/// </para>
/// <para>
/// A toggle of several settings (Render Whitespace is the spaces and the tabs) writes them in one write, so the editors apply them once. A write that fails is logged and reported
/// to the user in a box, and nothing changes. Toggling the minimap on while the scroll map is off turns the scroll map on too, because the minimap is drawn in front of it
/// and the user would see nothing.
/// </para>
/// <para>
/// A project-scoped startup step. It registers after the commands of the window (<c>ViewCommands</c>), so the items join the View menu that those made and the menus keep
/// their order: the order of the menus is the order of the first registration.
/// </para>
/// </remarks>
internal sealed class EditorViewCommands(
	CommandHost host,
	ISettings settings,
	DocumentPrompts prompts,
	ILocalizationService localization,
	ILogger<EditorViewCommands> logger) : IStudioStartupStep, IDisposable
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
		yield return Toggle(EditorCommandIds.ViewToggleMinimap, [EditorSettings.Minimap], needs: [EditorSettings.OverviewRuler]);
	}

	// A toggle of a view option: on when any of its settings is on, and every one of them takes the new value. Switching it on also switches on the settings that it needs.
	private CommandDescriptor Toggle(string id, SettingDescriptor<bool>[] descriptors, SettingDescriptor<bool>[]? needs = null, bool beginsGroup = false)
		=> CommandDescriptor
			.CreateWithoutResult(id, CommandKind.Action, (_, cancellationToken) => ToggleAsync(descriptors, needs ?? [], cancellationToken))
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

	private async Task ToggleAsync(SettingDescriptor<bool>[] descriptors, SettingDescriptor<bool>[] needs, CancellationToken cancellationToken)
	{
		bool value = !IsOn(descriptors);

		List<SettingValue> values = [.. descriptors.Select(descriptor => new SettingValue(descriptor, value))];

		if (value)
			values.AddRange(needs.Where(need => !settings.Get(need)).Select(static need => new SettingValue(need, true)));

		// A project that overrides a setting would hide a change of the user, so the change goes where the effective value lives.
		SettingScopes scope = settings.HasProjectScope && values.Any(item => settings.IsSet(item.Descriptor, SettingScopes.Project)) ? SettingScopes.Project : SettingScopes.User;
		SettingsWriteResult result = await settings.SetValuesAsync(values, scope, cancellationToken).ConfigureAwait(true);

		if (result.Succeeded)
			return;

		string option = localization[descriptors[0].Title.Key];

		logger.LogWarning("The view option {Option} could not be written to the {Scope} settings: {Outcome} ({Reason}).", descriptors[0].Id, scope, result.Outcome, result.Reason);

		await prompts
			.ReportErrorAsync(localization.Format("~TombIDE.Edit.ViewOptionFailedPrompt", option, result.Reason ?? result.Outcome.ToString()), localization["~TombIDE.Edit.ViewOptionFailedCaption"], cancellationToken)
			.ConfigureAwait(true);
	}

	private void Follow(SettingDescriptor<bool> descriptor, string commandId)
		=> _subscriptions.Add(settings.Subscribe(descriptor, _ => host.RaiseCommandStateChanged(commandId)));
}
