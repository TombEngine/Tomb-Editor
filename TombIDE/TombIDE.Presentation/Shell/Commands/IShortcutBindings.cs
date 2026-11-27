using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// What happened to a change of a shortcut.
/// </summary>
/// <param name="IsApplied">Whether the shortcut was changed.</param>
/// <param name="Problem">Why it was not, when the text is not a shortcut or it could not be kept; otherwise <see langword="null"/>.</param>
/// <param name="ConflictingCommandId">The id of the command that has the shortcut already, when that is why it was not changed.</param>
public sealed record ShortcutChangeResult(bool IsApplied, string? Problem, string? ConflictingCommandId = null)
{
	/// <summary>Gets the result of a change that was made.</summary>
	public static ShortcutChangeResult Applied { get; } = new(true, null);
}

/// <summary>
/// The central registry of the keyboard shortcuts of the shell, as a view model sees it ([SHELL-SHORTCUT-INFRA]): the shortcut each command has now, the default that it can be restored to, a
/// change that is checked for conflicts and kept in the user's file, and a reset. The WPF layer implements it over the key bindings of the workbench.
/// </summary>
public interface IShortcutBindings : IShortcutTexts
{
	/// <summary>
	/// Gets the shortcut that a command has by default.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The text, or an empty string when the command has none.</returns>
	string GetDefault(string commandId);

	/// <summary>
	/// Tells whether the user changed the shortcut of a command.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns><see langword="true"/> when the shortcut is not the default.</returns>
	bool IsCustomized(string commandId);

	/// <summary>
	/// Changes the shortcut of a command. A shortcut that another command has is refused, and the problem names that command.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <param name="text">The shortcut as the user types it (<c>Ctrl+Alt+K</c>), or an empty text to remove it.</param>
	/// <returns>Whether it was applied, and if not, why.</returns>
	Task<ShortcutChangeResult> ChangeAsync(string commandId, string text);

	/// <summary>
	/// Restores the default shortcut of a command.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>A task that ends when the default is back.</returns>
	Task ResetAsync(string commandId);

	/// <summary>
	/// Restores the default shortcut of every command.
	/// </summary>
	/// <returns>A task that ends when the defaults are back.</returns>
	Task ResetAllAsync();
}
