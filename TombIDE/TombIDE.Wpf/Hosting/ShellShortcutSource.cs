using System.Linq;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.Wpf.Studio;
using TombLib.Workbench.Keys;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The shortcut source of the shell (F47): the commands of <see cref="ShellCommandCatalog"/> over the key bindings of the shell (<c>ShellKeyBindings.json</c>), with the titles and groups of the
/// Command Center. The keys of Launch Game, the project switcher, Back and Forward work everywhere (the Scripting Studio lets them through, <see cref="StudioFocus"/>); the others outside the Studio.
/// </summary>
public static class ShellShortcutSource
{
	/// <summary>
	/// Makes the source.
	/// </summary>
	/// <param name="keys">The key bindings of the shell.</param>
	/// <param name="catalog">The commands of the shell.</param>
	/// <returns>The source.</returns>
	public static WorkbenchShortcutSource Create(WorkbenchKeyBindings keys, ShellCommandCatalog catalog)
	{
		ShortcutCommand[] commands = [.. catalog.Commands.Select(command => new ShortcutCommand(
			command.Id,
			catalog.GetTitle(command),
			catalog.GetCategory(command),
			OrderOf(command.Category),
			PlaceOf(command.Id)))];

		return new WorkbenchShortcutSource(keys, commands);
	}

	/// <summary>
	/// Tells where the keys of a command of the shell work.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns><see cref="ShortcutPlace.Everywhere"/> for the commands whose keys the Studio lets through; otherwise <see cref="ShortcutPlace.Shell"/>.</returns>
	public static ShortcutPlace PlaceOf(string commandId)
		=> StudioFocus.KeepsKeyInStudio(commandId) ? ShortcutPlace.Everywhere : ShortcutPlace.Shell;

	// The groups of the shell come in the order of the Command Center, before the groups of the Studio; a group that is not in the order comes after them.
	private static int OrderOf(string category)
		=> ShellCommandCategories.GetOrder(category) is >= 0 and int order ? order : ShellCommandCategories.Order.Count;
}
