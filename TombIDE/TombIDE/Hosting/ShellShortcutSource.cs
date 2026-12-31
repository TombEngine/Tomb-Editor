using System.Collections.Generic;
using System.Linq;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.Studio;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Keys;

namespace TombIDE.Hosting;

/// <summary>
/// The shortcut source of the shell: the commands of <see cref="ShellCommandCatalog"/> over the key bindings of the shell (<c>ShellKeyBindings.json</c>), with the titles and groups of the
/// Command Center. The keys of Launch Game, the project switcher, Back and Forward work everywhere (the Scripting Studio lets them through, <see cref="StudioFocus"/>); the others outside the Studio.
/// </summary>
public static class ShellShortcutSource
{
	/// <summary>
	/// Makes the source.
	/// </summary>
	/// <param name="keys">The key bindings of the shell.</param>
	/// <param name="catalog">The commands of the shell.</param>
	/// <param name="extensions">The commands of the extensions, or <see langword="null"/> for none. They come in one group after those of the shell, and the title names the extension, because the
	/// commands of all of them share the group.</param>
	/// <param name="extensionsCategory">The title of that group.</param>
	/// <returns>The source.</returns>
	public static WorkbenchShortcutSource Create(WorkbenchKeyBindings keys, ShellCommandCatalog catalog, IEnumerable<ExtensionCommandEntry>? extensions = null, string extensionsCategory = "")
	{
		IEnumerable<ShortcutCommand> shellCommands = catalog.Commands.Select(command => new ShortcutCommand(
			command.Id,
			catalog.GetTitle(command),
			catalog.GetCategory(command),
			OrderOf(command.Category),
			PlaceOf(command.Id)));
		IEnumerable<ShortcutCommand> extensionCommands = (extensions ?? []).Select(entry => new ShortcutCommand(
			entry.Id,
			$"{entry.Extension.Manifest.Name}: {entry.Command.Title}",
			extensionsCategory,
			ShellCommandCategories.Order.Count,
			ShortcutPlace.Everywhere));

		return new WorkbenchShortcutSource(keys, [.. shellCommands, .. extensionCommands]);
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
