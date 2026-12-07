using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// One set of key bindings that the shortcut table edits (F47): its commands with where their keys work, their keys now and by default, and the check and the write of a change. The
/// shell and the Scripting Studio each give one, over their own file; the command ids of two sources never meet.
/// </summary>
public interface IShortcutSource
{
	/// <summary>
	/// Gets the commands of the source.
	/// </summary>
	IReadOnlyList<ShortcutCommand> Commands { get; }

	/// <summary>
	/// Gets the keys that a command has now.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The chords, or an empty list.</returns>
	IReadOnlyList<KeyChord> GetBindings(string commandId);

	/// <summary>
	/// Gets the keys that a command has by default.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The chords, or an empty list.</returns>
	IReadOnlyList<KeyChord> GetDefaults(string commandId);

	/// <summary>
	/// Gets the text of one stroke under the keyboard layout in use.
	/// </summary>
	/// <param name="stroke">The stroke.</param>
	/// <returns>The text, such as <c>Ctrl+Shift+P</c>.</returns>
	string GetDisplayText(KeyStroke stroke);

	/// <summary>
	/// Checks keys for a command against the other commands of the source and the rules of the library (a chord that starts another, a key that the host keeps).
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <param name="chords">The keys.</param>
	/// <returns>The outcome, with the command that is in the way when one is.</returns>
	KeyBindingValidationResult Validate(string commandId, IReadOnlyList<KeyChord> chords);

	/// <summary>
	/// Gives a command keys and writes the file of the source; a command of the source that had one of the keys loses it.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <param name="chords">The keys.</param>
	/// <param name="cancellationToken">A token that cancels the write.</param>
	/// <returns>The outcome.</returns>
	Task<KeyBindingOutcome> ApplyAsync(string commandId, IReadOnlyList<KeyChord> chords, CancellationToken cancellationToken);

	/// <summary>
	/// Gives a command its default keys back, which removes it from the file of the source.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <param name="cancellationToken">A token that cancels the write.</param>
	/// <returns>The outcome.</returns>
	Task<KeyBindingOutcome> ResetAsync(string commandId, CancellationToken cancellationToken);

	/// <summary>
	/// Tells the source that the table wrote its changes, so the other users of its file read it again (every open Scripting Studio, for the source of the Studio).
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>A task that ends when the change was passed on.</returns>
	Task NotifyAppliedAsync(CancellationToken cancellationToken);
}
