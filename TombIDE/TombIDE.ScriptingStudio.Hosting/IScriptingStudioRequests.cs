using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Integration;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The requests that TombIDE (ProjectMaster) makes of the studio: one asynchronous API that replaces the <c>IDE.ScriptEditor_*</c> events (plan T27).
/// </summary>
/// <remarks>
/// <para>
/// Each request works whether the target script files are open in the studio or not, and each is one undo step. The callers await
/// a request from an async event handler and never block on it (plan T40). A request that the engine of the project does not support completes
/// without a change, as the old events did when nobody listened.
/// </para>
/// <para>
/// The studio draws attention to its tab through <see cref="IScriptingStudioHost.ExternalContentChanged"/> when a request changed a file in the
/// background.
/// </para>
/// </remarks>
public interface IScriptingStudioRequests
{
	/// <summary>
	/// Reports what the scripts already contain about a level (the old script and string presence checks).
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>Whether the level has a script entry and a language string; both <see langword="false"/> when the engine has no script integration.</returns>
	Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Registers a new level in the scripts: its script entry and its language string (the old "append level script" and "add level string").
	/// </summary>
	/// <param name="level">The level to register.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>A task that completes when the scripts are changed.</returns>
	Task RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken = default);

	/// <summary>
	/// Renames a level in the scripts, in its script entry and its language string.
	/// </summary>
	/// <param name="oldName">The current name of the level.</param>
	/// <param name="newName">The new name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>A task that completes when the scripts are changed.</returns>
	Task RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Adds the entry of an installed plugin to the script (TRNG: <c>Plugin=</c>).
	/// </summary>
	/// <param name="pluginName">The name of the plugin, without extension.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>A task that completes when the script is changed.</returns>
	Task AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Adds an ExtraNG string to the main language file, with the next free index (TRNG).
	/// </summary>
	/// <param name="text">The text of the string.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>A task that completes when the language file is changed.</returns>
	Task AddNgStringAsync(string text, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells the studio that the plugins of the project changed, so it reads the plugin mnemonics again (catalog, highlighting and the
	/// compiler diagnostics); this replaces the old "reload syntax highlighting" request.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>A task that completes when the studio has been told.</returns>
	Task PluginsChangedAsync(CancellationToken cancellationToken = default);
}
