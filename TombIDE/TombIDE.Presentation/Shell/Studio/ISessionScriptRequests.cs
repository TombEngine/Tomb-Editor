using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Game;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// What the pages of a session ask of the scripts of its project: whether a level has its script entry and its string, the registration of a new level, the rename of a
/// level, the references of a new plugin, and the notice that the plugins changed. Each request goes to the Scripting Studio of the session that the pages belong to, and works whether
/// the script files are open in it or not; a session without a studio changes nothing.
/// </summary>
/// <remarks>
/// <para>
/// The types are the ones that the Core services produce (<see cref="ScriptRegistration"/>, <see cref="LevelScriptStatus"/>, <see cref="PluginScriptRequest"/>): Core defines them so that it
/// needs no reference to the studio, and the layer that hosts the studio maps them to the types of the studio's own requests, for one session.
/// </para>
/// <para>
/// The name of a picture in a script (<see cref="IScriptReferenceChanger"/>, the Game page) is changed by the studio in its document, so that an open game flow file or
/// <c>Gameflow.lua</c> stays in step with the change and the edit is one undo step there.
/// </para>
/// <para>
/// A request is awaited from an async command, never waited for on the UI thread.
/// </para>
/// </remarks>
public interface ISessionScriptRequests : IScriptReferenceChanger
{
	/// <summary>
	/// Asks what the scripts already hold about a level.
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>Whether the level has a script entry and a string; both <see langword="false"/> when the engine has no script integration or the session has no studio.</returns>
	Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Registers a new level in the scripts: its script entry and its string.
	/// </summary>
	/// <param name="registration">What the level creation or import produced.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the scripts were changed; <see langword="false"/> when they have no place for the level, or the session has no studio.</returns>
	Task<bool> RegisterLevelAsync(ScriptRegistration registration, CancellationToken cancellationToken = default);

	/// <summary>
	/// Renames a level in the scripts, in its entry and its string.
	/// </summary>
	/// <param name="oldName">The current name of the level.</param>
	/// <param name="newName">The new name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the scripts were changed; <see langword="false"/> when the name was found in no place that can be changed, or the session has no studio.</returns>
	Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Works out whether a level could be renamed in the scripts and removed from them, without changing anything.
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>Whether <see cref="RenameLevelAsync"/> and <see cref="RemoveLevelAsync"/> would change the scripts.</returns>
	Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes a level from the scripts, its entry and its string. What cannot be told apart from other code stays, so ask <see cref="GetLevelStatusAsync"/> afterwards.
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the scripts were changed; <see langword="false"/> when nothing could be removed, because other code uses the level or several levels have the name.</returns>
	Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Adds the references of an installed plugin to the scripts: its <c>Plugin=</c> entry and its string.
	/// </summary>
	/// <param name="plugin">What the installation of the plugin produced.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>A task that is complete when the scripts are changed.</returns>
	Task AddPluginAsync(PluginScriptRequest plugin, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells the studio that the plugins of the project changed (installed, removed, deployed), so that it reads the plugin mnemonics again.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>A task that is complete when the studio has been told.</returns>
	Task PluginsChangedAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Gets a value indicating whether <see cref="OpenAtAsync"/> can show a place in a script: it can when the session has a Scripting Studio, and not when it has none.
	/// </summary>
	bool CanOpenAt { get; }

	/// <summary>
	/// Opens a script in the Scripting Studio of the session, or shows its tab, with the caret at a place (the name of a picture on the Game page).
	/// </summary>
	/// <param name="location">The file and the place in it.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the caret is at the place; <see langword="false"/> when the file cannot be opened, or the session has no studio.</returns>
	Task<bool> OpenAtAsync(ScriptLocation location, CancellationToken cancellationToken = default);
}

/// <summary>
/// The requests of a session that has no studio: nothing is defined and nothing changes.
/// </summary>
public sealed class NoScriptRequests : ISessionScriptRequests
{
	private static readonly FileScriptReferenceChanger s_files = new();

	/// <summary>Gets the one instance.</summary>
	public static NoScriptRequests Instance { get; } = new();

	/// <inheritdoc/>
	public Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
		=> Task.FromResult(new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false));

	/// <inheritdoc/>
	public Task<bool> RegisterLevelAsync(ScriptRegistration registration, CancellationToken cancellationToken = default)
		=> Task.FromResult(false);

	/// <inheritdoc/>
	public Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
		=> Task.FromResult(false);

	/// <inheritdoc/>
	public Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default)
		=> Task.FromResult((false, false));

	/// <inheritdoc/>
	public Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default)
		=> Task.FromResult(false);

	/// <inheritdoc/>
	public Task AddPluginAsync(PluginScriptRequest plugin, CancellationToken cancellationToken = default)
		=> Task.CompletedTask;

	/// <inheritdoc/>
	public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
		=> Task.CompletedTask;

	/// <inheritdoc/>
	public bool CanOpenAt => false;

	/// <inheritdoc/>
	public Task<bool> OpenAtAsync(ScriptLocation location, CancellationToken cancellationToken = default)
		=> Task.FromResult(false);

	/// <inheritdoc/>
	/// <remarks>The one request that is not dropped: a picture that was written must be named by the script, so the file of the script is changed itself, atomically.</remarks>
	public Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
		=> s_files.ChangeAsync(change, cancellationToken);
}
