using System.Collections.Generic;
using System.Linq;
using TombIDE.Presentation.Game;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The commands of the registry that a page of the project in front answers (<see cref="Pages.IPageCommandSource"/>), and where their keys work. A page command is in the catalog and has its
/// default key like any other, but its key must not take the key of a text box (Delete, F2, Enter, Alt+Up), so it works only while the keyboard focus is in the part of the page that the command
/// is for: the list of levels, the list of plugins. The Command Center and the buttons run it from anywhere. The registry gives a chord to one command, so a key that two pages use for the same
/// action (Delete) is one command, <see cref="ShellCommandIds.DeleteSelected"/>, that the page in front answers with its own command.
/// </summary>
public static class ShellPageCommands
{
	/// <summary>The key scope of the list of levels in the Level Manager: the commands that work on the selected level.</summary>
	public const string LevelListScope = "levels.list";

	/// <summary>The key scope of the list of plugins in the Plugin Manager: the commands that work on the selected plugin.</summary>
	public const string PluginListScope = "plugins.list";

	// The commands of the pages that answer DeleteSelected; their key is the key of DeleteSelected unless the user gave them one of their own.
	private static readonly string[] s_deleteIds = [ShellCommandIds.LevelDelete, ShellCommandIds.PluginRemove];

	/// <summary>Gets the ids of the commands that work on the selected level; their keys work in the list of levels.</summary>
	public static IReadOnlyList<string> LevelListIds { get; } =
	[
		ShellCommandIds.LevelOpenInEditor,
		ShellCommandIds.LevelRebuild,
		ShellCommandIds.LevelMoveUp,
		ShellCommandIds.LevelMoveDown,
		ShellCommandIds.LevelRename,
		ShellCommandIds.LevelDelete
	];

	/// <summary>Gets the ids of the commands that work on the selected plugin; their keys work in the list of plugins.</summary>
	public static IReadOnlyList<string> PluginListIds { get; } =
	[
		ShellCommandIds.PluginOpenFolder,
		ShellCommandIds.PluginRemove
	];

	/// <summary>
	/// Gets the ids of the commands that a page answers: those of the list of levels, and the commands of the project as a whole that the Level Manager has, those of the Plugin Manager, and
	/// <see cref="ShellCommandIds.DeleteSelected"/>, which every page with a list answers with its own command.
	/// </summary>
	public static IReadOnlyList<string> Ids { get; } =
	[
		.. LevelListIds,
		ShellCommandIds.LevelRebuildAll,
		ShellCommandIds.LevelPublish,
		ShellCommandIds.LevelDeleteLogs,
		.. PluginListIds,
		ShellCommandIds.PluginInstallArchive,
		ShellCommandIds.PluginInstallFolder,
		ShellCommandIds.PluginRefresh,
		ShellCommandIds.PluginDownload,
		ShellCommandIds.DeleteSelected,
		.. GameCommandIds.Fixed,
		.. GameCommandIds.GetSlotCommands().Select(static command => command.CommandId)
	];

	/// <summary>
	/// Gets the parts of a page that a command's key works in.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>
	/// The scopes (<see cref="LevelListScope"/>, <see cref="PluginListScope"/>; both for <see cref="ShellCommandIds.DeleteSelected"/>), or an empty list for a command whose key works anywhere in
	/// the window.
	/// </returns>
	public static IReadOnlyList<string> GetKeyScopes(string commandId)
	{
		if (commandId == ShellCommandIds.DeleteSelected)
			return [LevelListScope, PluginListScope];

		if (LevelListIds.Contains(commandId))
			return [LevelListScope];

		return PluginListIds.Contains(commandId) ? [PluginListScope] : [];
	}

	/// <summary>
	/// Gets the shortcut that runs a page command, as a tooltip or a menu names it: the command's own, or, for a command that a page answers <see cref="ShellCommandIds.DeleteSelected"/> with
	/// (Delete Level, Remove Plugin from Project), the shortcut of that command.
	/// </summary>
	/// <param name="shortcuts">The shortcuts as they are bound now.</param>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The text, or an empty string when no key runs the command.</returns>
	public static string GetShortcut(IShortcutTexts shortcuts, string commandId)
	{
		string own = shortcuts.Get(commandId);

		return own.Length == 0 && s_deleteIds.Contains(commandId) ? shortcuts.Get(ShellCommandIds.DeleteSelected) : own;
	}
}
