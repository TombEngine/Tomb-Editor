using CommunityToolkit.Mvvm.ComponentModel;

namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// One command in the shortcut table.
/// </summary>
public sealed partial class ShortcutRow : ObservableObject
{
	[ObservableProperty]
	private string _shortcut = string.Empty;

	[ObservableProperty]
	private bool _isChanged;

	/// <summary>The tip of a shortcut that differs from the default, or <see langword="null"/>.</summary>
	[ObservableProperty]
	private string? _changeNote;

	internal ShortcutRow(ShortcutCommand command, IShortcutSource source, string where)
	{
		Command = command;
		Source = source;
		Where = where;
	}

	/// <summary>Gets the command.</summary>
	public ShortcutCommand Command { get; }

	/// <summary>Gets the source that holds the keys of the command.</summary>
	public IShortcutSource Source { get; }

	/// <summary>Gets the id of the command.</summary>
	public string CommandId => Command.CommandId;

	/// <summary>Gets the title of the command.</summary>
	public string Title => Command.Title;

	/// <summary>Gets the group of the command (its menu).</summary>
	public string Category => Command.Category;

	/// <summary>Gets where the shortcut works, as the table shows it.</summary>
	public string Where { get; }
}
