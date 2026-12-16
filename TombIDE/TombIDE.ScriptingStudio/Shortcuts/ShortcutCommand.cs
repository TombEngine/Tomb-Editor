namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// A command of a shortcut source, as the shortcut table lists it.
/// </summary>
/// <param name="CommandId">The id of the command, which is its key in the file of the source.</param>
/// <param name="Title">The title of the command.</param>
/// <param name="Category">The group of the command (its menu), or an empty text.</param>
/// <param name="CategoryOrder">The place of the group among the groups of the table; groups of the same place are sorted by name.</param>
/// <param name="Place">Where the keys of the command work.</param>
public sealed record ShortcutCommand(string CommandId, string Title, string Category, int CategoryOrder, ShortcutPlace Place);
