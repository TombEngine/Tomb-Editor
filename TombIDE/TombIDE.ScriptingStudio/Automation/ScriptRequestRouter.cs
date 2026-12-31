using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Navigation;
using TombLib.Scripting;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Automation;

/// <summary>
/// Answers the requests of the shell: each goes to the script integration of the engine profile of the project or, for the plugin
/// change, to the parts of the studio that follow the plugins.
/// </summary>
/// <remarks>
/// <para>
/// The router knows no engine: the profile of the workspace names its integration, and an engine-specific request is an optional interface of that
/// integration, asked by type. An engine without an integration, or without the optional interface, makes the request a logged no-op, as the old events
/// were when nobody listened. The edits go to the <see cref="IWorkspaceEditSink"/> of the documents core.
/// </para>
/// <para>
/// A scoped service: one router per opened project.
/// </para>
/// </remarks>
internal sealed class ScriptRequestRouter : IScriptingStudioRequests
{
	private readonly ScriptWorkspace _workspace;
	private readonly IReadOnlyList<IScriptIntegrationFactory> _factories;
	private readonly IWorkspaceEditSink _sink;
	private readonly IReadOnlyList<IStudioPluginsListener> _pluginsListeners;
	private readonly ProjectScope _projectScope;
	private readonly IDocumentSnapshotSource _snapshots;
	private readonly INavigationService _navigation;
	private readonly ILogger<ScriptRequestRouter> _logger;

	private IEngineScriptIntegration? _integration;
	private bool _integrationResolved;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptRequestRouter"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the opened project.</param>
	/// <param name="factories">The integration factories that modules registered.</param>
	/// <param name="sink">The sink that applies edits.</param>
	/// <param name="pluginsListeners">The parts of the studio that follow the plugins.</param>
	/// <param name="projectScope">The scope of the project, which carries the way back to the host.</param>
	/// <param name="snapshots">The current text of the files of the project, open or not.</param>
	/// <param name="navigation">The way to jump to a place in a file.</param>
	/// <param name="logger">The logger.</param>
	public ScriptRequestRouter(
		ScriptWorkspace workspace,
		IEnumerable<IScriptIntegrationFactory> factories,
		IWorkspaceEditSink sink,
		IEnumerable<IStudioPluginsListener> pluginsListeners,
		ProjectScope projectScope,
		IDocumentSnapshotSource snapshots,
		INavigationService navigation,
		ILogger<ScriptRequestRouter> logger)
	{
		_workspace = workspace;
		_factories = [.. factories];
		_sink = sink;
		_pluginsListeners = [.. pluginsListeners];
		_projectScope = projectScope;
		_snapshots = snapshots;
		_navigation = navigation;
		_logger = logger;
	}

	/// <inheritdoc/>
	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		IEngineScriptIntegration? integration = GetIntegration();

		if (integration is null)
		{
			_logger.LogDebug("Level status of '{Level}': the engine profile '{Profile}' has no script integration.", levelName, _workspace.Profile.Id);

			return new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false);
		}

		return await integration.GetLevelStatusAsync(levelName, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public async Task<bool> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		IEngineScriptIntegration? integration = GetIntegrationOrWarn("register the level '" + level.LevelName + "'");

		if (integration is null)
			return false;

		WorkspaceEdit edit = await integration.RegisterLevelAsync(level, cancellationToken).ConfigureAwait(true);

		await ApplyAsync(edit, "Register level " + level.LevelName, cancellationToken).ConfigureAwait(true);

		return edit.HasChanges;
	}

	/// <inheritdoc/>
	public async Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		IEngineScriptIntegration? integration = GetIntegrationOrWarn($"rename the level '{oldName}'");

		if (integration is null)
			return false;

		WorkspaceEdit edit = await integration.RenameLevelAsync(oldName, newName, cancellationToken).ConfigureAwait(true);

		await ApplyAsync(edit, $"Rename level {oldName} to {newName}", cancellationToken).ConfigureAwait(true);

		return edit.HasChanges;
	}

	/// <inheritdoc/>
	public async Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		if (GetIntegration() is not { } integration)
			return (false, false);

		// The edits are worked out and dropped. Any other name does for the rename.
		WorkspaceEdit rename = await integration.RenameLevelAsync(levelName, levelName + " 2", cancellationToken).ConfigureAwait(true);
		WorkspaceEdit removal = await integration.RemoveLevelAsync(levelName, cancellationToken).ConfigureAwait(true);

		return (rename.HasChanges, removal.HasChanges);
	}

	/// <inheritdoc/>
	public async Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		IEngineScriptIntegration? integration = GetIntegrationOrWarn($"remove the level '{levelName}'");

		if (integration is null)
			return false;

		WorkspaceEdit edit = await integration.RemoveLevelAsync(levelName, cancellationToken).ConfigureAwait(true);

		if (!edit.HasChanges)
			_logger.LogWarning("The level {Level} was not removed from the scripts: nothing there surely belongs to it.", levelName);

		await ApplyAsync(edit, "Remove level " + levelName, cancellationToken).ConfigureAwait(true);

		return edit.HasChanges;
	}

	/// <inheritdoc/>
	public async Task AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		ITrngScriptIntegration? trng = GetOptionalInterface<ITrngScriptIntegration>("add the plugin entry '" + pluginName + "'");

		if (trng is null)
			return;

		WorkspaceEdit edit = await trng.AddPluginEntryAsync(pluginName, cancellationToken).ConfigureAwait(true);

		await ApplyAsync(edit, "Add plugin entry " + pluginName, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public async Task AddNgStringAsync(string text, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		ITrngScriptIntegration? trng = GetOptionalInterface<ITrngScriptIntegration>("add the string '" + text + "'");

		if (trng is null)
			return;

		WorkspaceEdit edit = await trng.AddNgStringAsync(text, cancellationToken).ConfigureAwait(true);

		await ApplyAsync(edit, "Add string " + text, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public async Task PluginsChangedAsync(CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		foreach (IStudioPluginsListener listener in _pluginsListeners)
			await listener.OnPluginsChangedAsync(cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public async Task<bool> ChangeTextAsync(string file, Func<string, IReadOnlyList<ScriptTextChange>?> compute, string description, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		if (await _snapshots.GetSnapshotAsync(file, cancellationToken).ConfigureAwait(true) is not { } snapshot)
		{
			_logger.LogWarning("Cannot change {File}: it was not found.", file);

			return false;
		}

		IReadOnlyList<ScriptTextChange>? changes = compute(snapshot.GetText(0, snapshot.TextLength));

		if (changes is null)
			return false;

		if (changes.Count == 0)
			return true;

		TextEdit[] edits = [.. changes.Select(change => new TextEdit(new TextPositionRange(SnapshotEdits.GetPosition(snapshot, change.Offset), SnapshotEdits.GetPosition(snapshot, change.Offset + change.Length)), change.Text))];

		await ApplyAsync(new WorkspaceEdit([new TextDocumentEdit(DocumentUri.FromLocalPath(file), edits)]), description, cancellationToken).ConfigureAwait(true);

		return true;
	}

	/// <inheritdoc/>
	public async Task<bool> OpenAtAsync(string file, int line, int column, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		// The same way as a jump to a definition: the file opens or its tab is shown, the caret goes to the place and the place that the user leaves joins the history.
		return await _navigation.GoToAsync(NavigationTarget.ForPosition(file, line, column), cancellationToken: cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public async Task<bool> HasUnsavedChangesAsync(string file, CancellationToken cancellationToken = default)
	{
		await WaitForStartupAsync(cancellationToken).ConfigureAwait(true);

		// The source of the text of the documents knows which of them are open; one that does not know has no unsaved text to tell of.
		return _snapshots is IUnsavedDocumentSource unsaved && await unsaved.HasUnsavedChangesAsync(file, cancellationToken).ConfigureAwait(true);
	}

	// A request that arrives while the studio starts waits for the end of the startup, so the settings that decide how a file is read and written are loaded before the request touches
	// one; a studio that was never started answers at once.
	private Task WaitForStartupAsync(CancellationToken cancellationToken)
		=> _projectScope.Startup.WaitAsync(cancellationToken);

	private async Task ApplyAsync(WorkspaceEdit edit, string description, CancellationToken cancellationToken)
	{
		if (!edit.HasChanges)
			return;

		await _sink.ApplyAsync(edit, description, cancellationToken).ConfigureAwait(true);

		// The user did not work in these files: the host draws attention to the studio's tab, as the old studio did for a silent action.
		_projectScope.IndicateExternalChange();
	}

	private IEngineScriptIntegration? GetIntegrationOrWarn(string action)
	{
		IEngineScriptIntegration? integration = GetIntegration();

		if (integration is null)
			_logger.LogWarning("Cannot {Action}: the engine profile '{Profile}' has no script integration.", action, _workspace.Profile.Id);

		return integration;
	}

	private T? GetOptionalInterface<T>(string action)
		where T : class
	{
		IEngineScriptIntegration? integration = GetIntegrationOrWarn(action);

		if (integration is null)
			return null;

		if (integration is T optional)
			return optional;

		_logger.LogWarning("Cannot {Action}: the script integration of the engine profile '{Profile}' does not support {Interface}.", action, _workspace.Profile.Id, typeof(T).Name);

		return null;
	}

	private IEngineScriptIntegration? GetIntegration()
	{
		if (_integrationResolved)
			return _integration;

		_integrationResolved = true;

		if (_workspace.Profile.IntegrationId is { } id)
			_integration = _factories.FirstOrDefault(factory => factory.Id == id)?.Create(_workspace);

		return _integration;
	}
}
