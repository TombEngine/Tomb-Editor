using System;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// Where the shell tells the user what it just did without interrupting: the message at the left of the status bar ("Started Verdant Temple"). It is implemented by the status bar
/// view model; the actions of a project report through it, so they need no view model of the window.
/// </summary>
public interface IShellStatus
{
	/// <summary>
	/// Shows a message in the status bar until the next one or until it is cleared.
	/// </summary>
	/// <param name="message">The message.</param>
	void Report(string message);

	/// <summary>
	/// Shows a message with one action next to it ("Removed Verdant Temple from the list. Undo"); the action stays offered until the next message.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="actionText">The text of the action.</param>
	/// <param name="action">What the action does.</param>
	void Report(string message, string actionText, Action action)
		=> Report(message);
}
