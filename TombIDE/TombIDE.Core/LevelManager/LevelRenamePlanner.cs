using System;
using System.IO;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// What the scripts of the engine already say about a level, as the Scripting Studio reports it. A rename of the script entries is only possible when the entries that the engine
/// keeps for a level are there.
/// </summary>
/// <param name="ScriptEntryDefined">Whether the main script has an entry for the level.</param>
/// <param name="StringDefined">Whether the language file has the name of the level.</param>
public sealed record LevelScriptStatus(bool ScriptEntryDefined, bool StringDefined)
{
	/// <summary>Gets a value indicating whether the level has both, as the engine needs them. An engine that keeps no names apart from the entries has them together.</summary>
	public bool IsComplete => ScriptEntryDefined && StringDefined;
}

/// <summary>
/// What the Rename Level page offers and has switched on, for the name that is typed.
/// </summary>
/// <param name="CanRenameFolder">Whether the folder of the level can be renamed with it: the level is inside the levels folder, and the folder is not named like the new name already.</param>
/// <param name="ShouldRenameFolder">Whether the option is switched on.</param>
/// <param name="CanRenameScript">Whether the entries of the scripts can be renamed with it: every entry that the engine keeps for a level is there.</param>
/// <param name="ShouldRenameScript">Whether the option is switched on.</param>
/// <param name="Entries">The entries that the engine keeps for a level, which a rename changes: the page words the option after them.</param>
/// <param name="ShowScriptError">Whether the page says that the main script has no entry for the level, which the engine needs.</param>
/// <param name="ShowLanguageError">Whether the page says that the language file has no name for the level, which the engine needs.</param>
public sealed record LevelRenameChoices(
	bool CanRenameFolder,
	bool ShouldRenameFolder,
	bool CanRenameScript,
	bool ShouldRenameScript,
	LevelRenameEntries Entries,
	bool ShowScriptError,
	bool ShowLanguageError);

/// <summary>
/// The rules of the Rename Level page: which options are possible for a level, and how they follow the name that the user types. The entries that a rename
/// changes are a property of the engine (<see cref="LevelDefaults.RenameEntries"/>); what the scripts contain is what the studio reports.
/// </summary>
public static class LevelRenamePlanner
{
	/// <summary>
	/// The choices when the page opens.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level.</param>
	/// <param name="status">What the scripts say about the level.</param>
	/// <returns>The choices: both options are on when they are possible.</returns>
	public static LevelRenameChoices Initial(Project project, ProjectLevel level, LevelScriptStatus status)
	{
		LevelRenameEntries entries = project.Engine.Levels.RenameEntries;
		bool canRenameFolder = !level.IsExternal;
		(bool scriptError, bool languageError) = Errors(entries, status);
		bool canRenameScript = !scriptError && !languageError;

		return new LevelRenameChoices(canRenameFolder, canRenameFolder, canRenameScript, canRenameScript, entries, scriptError, languageError);
	}

	/// <summary>
	/// The choices after the user typed a name: the folder option is possible when the new name differs from the name of the folder, the script option when the name changed.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level.</param>
	/// <param name="status">What the scripts say about the level.</param>
	/// <param name="text">What the user typed.</param>
	/// <returns>The choices.</returns>
	public static LevelRenameChoices ForText(Project project, ProjectLevel level, LevelScriptStatus status, string text)
	{
		LevelRenameEntries entries = project.Engine.Levels.RenameEntries;
		(bool scriptError, bool languageError) = Errors(entries, status);
		string name = LevelNames.ValidateName(text) ?? string.Empty;
		bool nameChanged = name != level.Name;
		bool folderChanged = Path.GetFileName(level.Directory) != name;
		bool canRenameFolder = !level.IsExternal && folderChanged;
		bool canRenameScript = nameChanged && !scriptError && !languageError;

		return new LevelRenameChoices(canRenameFolder, canRenameFolder, canRenameScript, canRenameScript, entries, scriptError, languageError);
	}

	/// <summary>
	/// Tells whether the scripts have all that the engine keeps for a level, without which they are not renamed.
	/// </summary>
	/// <param name="engine">The engine.</param>
	/// <param name="status">What the scripts say about the level.</param>
	/// <returns><see langword="true"/> when nothing is missing.</returns>
	public static bool HasAllEntries(EngineDefinition engine, LevelScriptStatus status)
		=> Errors(engine.Levels.RenameEntries, status) is (false, false);

	/// <summary>
	/// Tells whether the typed name can be applied: something is left of it after the characters that cannot be used are removed.
	/// </summary>
	/// <param name="text">What the user typed.</param>
	/// <returns><see langword="true"/> when a name is left.</returns>
	public static bool CanApply(string text)
		=> LevelNames.ValidateName(text) is not null;

	// An entry that the engine keeps for a level and the scripts lack is an error that blocks the rename of the entries.
	private static (bool Script, bool Language) Errors(LevelRenameEntries entries, LevelScriptStatus status)
		=> (entries.HasFlag(LevelRenameEntries.Script) && !status.ScriptEntryDefined, entries.HasFlag(LevelRenameEntries.Language) && !status.StringDefined);
}
