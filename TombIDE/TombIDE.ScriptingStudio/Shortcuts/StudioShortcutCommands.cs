using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// Names the commands of the key bindings of the Scripting Studio for the shortcut table: the title from the string table (a command that shows a pane carries the title of the pane,
/// the same text as the View menu), the group from the first part of the id, and the place from the scope that the command was declared with.
/// </summary>
public static class StudioShortcutCommands
{
	/// <summary>
	/// Gets the place of the groups of the Studio among the groups of the table: after the groups of a host, by name.
	/// </summary>
	public const int CategoryOrder = int.MaxValue;

	/// <summary>
	/// Makes the source of the keys of the Studio.
	/// </summary>
	/// <param name="keys">The key bindings of the Studio.</param>
	/// <param name="localization">The texts.</param>
	/// <param name="applied">Passes a written change on to the open studios, or <see langword="null"/> when the key bindings are the only user of the file.</param>
	/// <returns>The source.</returns>
	public static WorkbenchShortcutSource CreateSource(WorkbenchKeyBindings keys, ILocalizationService localization, Func<CancellationToken, Task>? applied = null)
		=> new(keys, Describe(keys, localization), applied);

	/// <summary>
	/// Names every command of the key bindings of the Studio.
	/// </summary>
	/// <param name="keys">The key bindings of the Studio.</param>
	/// <param name="localization">The texts.</param>
	/// <returns>The commands.</returns>
	public static IReadOnlyList<ShortcutCommand> Describe(WorkbenchKeyBindings keys, ILocalizationService localization)
	{
		return [.. keys.Descriptors.Select(descriptor => new ShortcutCommand(
			descriptor.CommandId,
			TitleOf(descriptor.CommandId, localization),
			CategoryOf(descriptor.CommandId, localization),
			CategoryOrder,
			keys.GetScope(descriptor.CommandId) == KeyScope.Editor ? ShortcutPlace.ScriptEditor : ShortcutPlace.Studio))];
	}

	private static string TitleOf(string commandId, ILocalizationService localization)
	{
		if (localization.TryGet("~TombIDE.Commands." + commandId, out string? title))
			return title;

		if (commandId.StartsWith(StudioCommandIds.ViewPanePrefix, StringComparison.Ordinal) && localization.TryGet("~TombIDE.Panes." + commandId[StudioCommandIds.ViewPanePrefix.Length..] + ".Title", out string? paneTitle))
			return paneTitle;

		return commandId;
	}

	private static string CategoryOf(string commandId, ILocalizationService localization)
		=> commandId.IndexOf('.', StringComparison.Ordinal) is > 0 and int dot && localization.TryGet("~TombIDE.Categories." + commandId[..dot], out string? category) ? category : string.Empty;
}
