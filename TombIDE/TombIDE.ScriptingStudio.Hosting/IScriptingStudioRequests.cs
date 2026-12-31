using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Integration;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The requests that the TombIDE shell makes of the studio: one asynchronous API that replaces the <c>IDE.ScriptEditor_*</c> events.
/// </summary>
/// <remarks>
/// <para>
/// Each request works whether the target script files are open in the studio or not, and each is one undo step. The callers await
/// a request from an async event handler and never block on it. A request that the engine of the project does not support completes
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
	/// <returns><see langword="true"/> when the scripts were changed; <see langword="false"/> when they have no place for the level, or the engine has no script integration.</returns>
	Task<bool> RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken = default);

	/// <summary>
	/// Renames a level in the scripts, in its script entry and its language string.
	/// </summary>
	/// <param name="oldName">The current name of the level.</param>
	/// <param name="newName">The new name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the scripts were changed; <see langword="false"/> when the name was found in no place that can be changed.</returns>
	Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Works out whether a level could be renamed in the scripts and removed from them, without changing anything.
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>Whether <see cref="RenameLevelAsync"/> and <see cref="RemoveLevelAsync"/> would change the scripts.</returns>
	Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes a level from the scripts: its script entry and its language string. What cannot be told apart from other code stays, so ask <see cref="GetLevelStatusAsync"/> afterwards.
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the scripts were changed; <see langword="false"/> when nothing could be removed, because other code uses the level or several levels have the name.</returns>
	Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default);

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

	/// <summary>
	/// Changes the text of a file of the project, open or not, in one undo step: <paramref name="compute"/> is given the text as it is now (an open document answers with its unsaved
	/// buffer) and answers the replacements to make. The studio knows nothing of what the text is: the caller does (the page of the game changes the name of a picture in a script this way).
	/// </summary>
	/// <param name="file">The absolute path of the file.</param>
	/// <param name="compute">Works out the replacements from the text; answers <see langword="null"/> when the change cannot be made, and an empty list when there is nothing to change.</param>
	/// <param name="description">The description of the edit, for the undo history.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the file has the change now (it was made, or it was there); <see langword="false"/> when the file is not there or the change cannot be made.</returns>
	Task<bool> ChangeTextAsync(string file, Func<string, IReadOnlyList<ScriptTextChange>?> compute, string description, CancellationToken cancellationToken = default);

	/// <summary>
	/// Opens a file of the project, or shows its tab when it is open, and puts the caret at a place in it, as a jump to a definition does (the place the user leaves joins the navigation history).
	/// </summary>
	/// <param name="file">The absolute path of the file.</param>
	/// <param name="line">The line of the caret, counted from 0.</param>
	/// <param name="column">The column of the caret in that line, counted from 0.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the caret is at the place; <see langword="false"/> when the file does not exist or cannot be opened. A place beyond the end of the text is the end.</returns>
	Task<bool> OpenAtAsync(string file, int line, int column, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells whether a file of the project is open in the studio with changes that are not saved. A change that the caller makes to such a file stays in the editor and is not on disk, so the
	/// caller asks first (the page of the game refuses to change the name of a picture in a script that has unsaved changes).
	/// </summary>
	/// <param name="file">The absolute path of the file.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns><see langword="true"/> when the file is open and has unsaved changes; <see langword="false"/> when it is not open, or equals its file.</returns>
	Task<bool> HasUnsavedChangesAsync(string file, CancellationToken cancellationToken = default)
		=> Task.FromResult(false);
}

/// <summary>
/// A replacement in a text that a request of the host asks the studio to make.
/// </summary>
/// <param name="Offset">The position of the first character that is replaced.</param>
/// <param name="Length">The number of characters that are replaced.</param>
/// <param name="Text">The new text.</param>
public readonly record struct ScriptTextChange(int Offset, int Length, string Text);
