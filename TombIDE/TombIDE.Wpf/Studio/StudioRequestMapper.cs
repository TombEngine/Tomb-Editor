using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Game;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.ScriptingStudio.Hosting;
using StudioLevelRegistration = TombLib.Scripting.Integration.LevelRegistration;
using StudioLevelStatus = TombLib.Scripting.Integration.LevelScriptStatus;

namespace TombIDE.Wpf.Studio;

/// <summary>
/// Maps what the pages of a session ask of the scripts (the types that the Core services produce) to the requests of the studio of that session (its own types), the one place where the two
/// vocabularies meet (plan step 8.1). Core defines <see cref="ScriptRegistration"/>, <see cref="LevelScriptStatus"/> and <see cref="PluginScriptRequest"/> so that it needs no reference to the studio;
/// each session has a mapper over its own studio, so that a request of a project reaches the studio of that project and no other, where the old IDE resolved one relay for the whole process.
/// </summary>
/// <param name="requests">The requests of the studio of the session.</param>
public sealed class StudioRequestMapper(IScriptingStudioRequests requests) : ISessionScriptRequests
{
	/// <inheritdoc/>
	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
	{
		StudioLevelStatus status = await requests.GetLevelStatusAsync(levelName, cancellationToken).ConfigureAwait(true);

		return new LevelScriptStatus(status.ScriptEntryDefined, status.StringDefined);
	}

	/// <inheritdoc/>
	public Task RegisterLevelAsync(ScriptRegistration registration, CancellationToken cancellationToken = default)
	{
		return requests.RegisterLevelAsync(new StudioLevelRegistration(registration.LevelName, registration.DataFileName, registration.AmbientSoundId, registration.Horizon), cancellationToken);
	}

	/// <inheritdoc/>
	public Task RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
		=> requests.RenameLevelAsync(oldName, newName, cancellationToken);

	/// <inheritdoc/>
	public async Task AddPluginAsync(PluginScriptRequest plugin, CancellationToken cancellationToken = default)
	{
		// The plugin is named in the script (Plugin=) and has its string in the language file, as the old plugin manager asked for both.
		await requests.AddPluginEntryAsync(plugin.PluginName, cancellationToken).ConfigureAwait(true);
		await requests.AddNgStringAsync(plugin.PluginName, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
		=> requests.PluginsChangedAsync(cancellationToken);

	/// <inheritdoc/>
	/// <remarks>The studio edits the document (open with its unsaved text, or closed), and the edits are worked out by Core from the text, so the studio needs no knowledge of the scripts.</remarks>
	public Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
	{
		return requests.ChangeTextAsync(
			change.File,
			text => ScriptReferenceEditor.Compute(text, change.Locator, change.OldValue, change.NewValue)?.Select(static edit => new ScriptTextChange(edit.Offset, edit.Length, edit.Text)).ToList(),
			"Change the name of a picture in " + System.IO.Path.GetFileName(change.File),
			cancellationToken);
	}
}
