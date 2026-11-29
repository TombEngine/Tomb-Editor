using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The commands of the registry that a page of the project in front answers (<see cref="Pages.IPageCommandSource"/>), and where their keys work. A page command is in the catalog and has its
/// default key like any other, but its key must not take the key of a text box (Delete, F2, Enter, Alt+Up), so it works only while the keyboard focus is in the part of the page that the command
/// is for: the list of levels, the list of plugins. The Command Center and the buttons run it from anywhere.
/// </summary>
public static class ShellPageCommands
{
	/// <summary>The key scope of the list of levels in the Level Manager: the commands that work on the selected level.</summary>
	public const string LevelListScope = "levels.list";

	/// <summary>The key scope of the list of plugins in the Plugin Manager: the commands that work on the selected plugin.</summary>
	public const string PluginListScope = "plugins.list";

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

	/// <summary>Gets the ids of the commands that a page answers: those of the list of levels, and the commands of the project as a whole that the Level Manager has, and those of the Plugin Manager.</summary>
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
		ShellCommandIds.PluginDownload
	];

	/// <summary>
	/// Gets the part of a page that a command's key works in.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The scope (<see cref="LevelListScope"/>, <see cref="PluginListScope"/>), or <see langword="null"/> for a command whose key works anywhere in the window.</returns>
	public static string? GetKeyScope(string commandId)
		=> LevelListIds.Contains(commandId) ? LevelListScope : PluginListIds.Contains(commandId) ? PluginListScope : null;
}
