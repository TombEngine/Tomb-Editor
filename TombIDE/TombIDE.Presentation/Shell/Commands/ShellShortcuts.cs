using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.Presentation.Game;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The default keyboard shortcuts of the shell ([SHELL-HOTKEYS], [SHELL-SHORTCUT-INFRA]): one table, written as the text that the user reads (<c>Ctrl+Alt+P</c>). The WPF layer turns the table into the
/// key bindings of the central registry, so the defaults are data here that a test can check, and the user's own bindings are layered over them by that registry.
/// </summary>
public static class ShellShortcuts
{
	/// <summary>
	/// The default shortcut of each command that has one. A command that is not in the table has none; the user can bind it.
	/// </summary>
	public static IReadOnlyDictionary<string, IReadOnlyList<string>> Defaults { get; } = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
	{
		[ShellCommandIds.LaunchGame] = ["F4"],
		[ShellCommandIds.OpenProjectFolder] = ["Shift+Alt+R"],
		[ShellCommandIds.SwitchProject] = ["Ctrl+Alt+P"],
		[ShellCommandIds.OpenProjectFile] = ["Ctrl+O"],
		[ShellCommandIds.GoToAnything] = ["Ctrl+P"],
		[ShellCommandIds.ShowAllCommands] = ["Ctrl+Shift+P"],
		[ShellCommandIds.NavigateBack] = ["Alt+Left", "MouseBack"],
		[ShellCommandIds.NavigateForward] = ["Alt+Right", "MouseForward"],
		[ShellCommandIds.LevelOpenInEditor] = ["Enter"],
		[ShellCommandIds.LevelRename] = ["F2"],
		[ShellCommandIds.DeleteSelected] = ["Delete"],
		[ShellCommandIds.LevelMoveUp] = ["Alt+Up"],
		[ShellCommandIds.LevelMoveDown] = ["Alt+Down"],
		[GameCommandIds.NextProblem] = ["F8"],
		[GameCommandIds.PreviousProblem] = ["Shift+F8"]
	};

	/// <summary>
	/// Gets the shortcuts that a command has by default, all of them.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The texts; empty when the command has no default shortcut.</returns>
	public static IReadOnlyList<string> GetDefaults(string commandId)
		=> Defaults.TryGetValue(commandId, out IReadOnlyList<string>? texts) ? texts : [];

	/// <summary>
	/// Gets the default shortcut that a command shows, the first one when it has several.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The text, or an empty string when the command has no default shortcut.</returns>
	public static string GetDefaultText(string commandId)
		=> Defaults.TryGetValue(commandId, out IReadOnlyList<string>? texts) && texts.Count > 0 ? texts[0] : string.Empty;

	/// <summary>
	/// Finds the chords that two commands share in the table, which the registry would refuse.
	/// </summary>
	/// <returns>The shortcut texts that more than one command claims; empty when the table has none.</returns>
	public static IReadOnlyList<string> FindConflicts()
		=> [.. Defaults.SelectMany(static pair => pair.Value.Select(text => (Text: text, Command: pair.Key)))
			.GroupBy(static entry => entry.Text, StringComparer.OrdinalIgnoreCase)
			.Where(static group => group.Select(static entry => entry.Command).Distinct(StringComparer.Ordinal).Count() > 1)
			.Select(static group => group.Key)];
}

/// <summary>
/// Tells a view model what shortcut a command shows now: the default, or the one that the user bound. The WPF layer answers from the registry of key bindings.
/// </summary>
public interface IShortcutTexts
{
	/// <summary>
	/// Gets the shortcut of a command as the user reads it.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The text, or an empty string when the command has no shortcut.</returns>
	string Get(string commandId);

	/// <summary>
	/// Raised after a binding changed, so a tooltip reads the text again.
	/// </summary>
	event EventHandler? Changed;
}

/// <summary>
/// The shortcut texts that are the defaults of <see cref="ShellShortcuts"/>, for a window whose registry is not there yet and for a test.
/// </summary>
public sealed class DefaultShortcutTexts : IShortcutTexts
{
	/// <inheritdoc/>
	public event EventHandler? Changed
	{
		add { }
		remove { }
	}

	/// <inheritdoc/>
	public string Get(string commandId)
		=> ShellShortcuts.GetDefaultText(commandId);
}
