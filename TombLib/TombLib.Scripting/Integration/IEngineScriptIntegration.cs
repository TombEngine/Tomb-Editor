using Nickelony.CodeKit.LanguageFeatures.Editing;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Integration;

/// <summary>
/// Answers the level requests of the host for one engine: whether a level is registered, registering a level and
/// renaming it.
/// </summary>
/// <remarks>
/// <para>
/// One integration exists per engine profile, selected by the profile's integration identifier. It reads and edits
/// documents through the document snapshots of the workspace, so it works whether the target files are open or
/// closed, and it returns <see cref="WorkspaceEdit"/> values that the host applies in one undo step. The edit
/// carries create-file and rename-file operations as well as text edits, because registering a level can create files.
/// </para>
/// <para>
/// Engine-specific requests are separate, optional interfaces of the integration (for example one that adds a plugin
/// entry); the host asks for them by type.
/// </para>
/// </remarks>
public interface IEngineScriptIntegration
{
	/// <summary>
	/// Reports what the scripts already contain about a level.
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>Whether the level has a script entry and a language string.</returns>
	Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken);

	/// <summary>
	/// Produces every change that registers a level for this engine, including new files.
	/// </summary>
	/// <param name="level">The level to register.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The edit to apply.</returns>
	Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken);

	/// <summary>
	/// Produces every change that renames a level, including level-specific files where the engine has them.
	/// </summary>
	/// <param name="oldName">The current name of the level.</param>
	/// <param name="newName">The new name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The edit to apply.</returns>
	Task<WorkspaceEdit> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken);

	/// <summary>
	/// Produces every change that takes a level out of the scripts, the reverse of <see cref="RegisterLevelAsync"/>: its script entry and its language string. Files that belong to the level (its Lua file) stay.
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The edit to apply. What cannot be told apart from other code is left out of it, so the caller reads the status of the level afterwards; an edit without changes means that nothing could be removed, as for a name that several levels have, or one that only a string has.</returns>
	Task<WorkspaceEdit> RemoveLevelAsync(string levelName, CancellationToken cancellationToken);
}
