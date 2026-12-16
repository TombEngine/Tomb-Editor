using System;
using System.Windows.Input;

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
	/// Shows the message of something that failed ("Creating Verdant Temple failed."). It goes away by itself after a few seconds and when the project in front changes, so that it is not read as a
	/// current error long after the user has dealt with it; the page that failed keeps its own, longer message.
	/// </summary>
	/// <param name="message">The message.</param>
	void ReportFailure(string message)
		=> Report(message);

	/// <summary>
	/// Shows a message with one action next to it ("Removed Verdant Temple from the list. Undo"); the action stays offered until the next message.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="actionText">The text of the action.</param>
	/// <param name="action">What the action does.</param>
	void Report(string message, string actionText, Action action)
		=> Report(message);

	/// <summary>
	/// Shows a message with one action that belongs to a project ("Undo" of a picture of the Game page). The action is offered only while that project is in front, and it ends when the
	/// project closes: the action of one project is never run on the files of another.
	/// </summary>
	/// <param name="owner">The project that the action belongs to (its view model).</param>
	/// <param name="message">The message.</param>
	/// <param name="actionText">The text of the action.</param>
	/// <param name="action">What the action does.</param>
	void Report(object owner, string message, string actionText, Action action)
		=> Report(message, actionText, action);

	/// <summary>
	/// Shows or hides the mini progress bar of the status bar, and the problem that stands next to it ("1 failed"): the running build of the project in front.
	/// </summary>
	/// <param name="fraction">How far the operation is, from 0 to 1, or <see langword="null"/> for no bar.</param>
	/// <param name="problemText">The problem, or <see langword="null"/> for none.</param>
	void ReportProgress(double? fraction, string? problemText)
	{ }

	/// <summary>
	/// Shows or hides the number of problems of a page of a project (the Game page: "3 problems"), which the status bar shows while that project is in front, and the command that goes to the next
	/// problem (F8).
	/// </summary>
	/// <param name="owner">The project that the problems belong to (its view model).</param>
	/// <param name="count">The number of problems; zero hides the item.</param>
	/// <param name="goToNext">Goes to the next problem, or <see langword="null"/>.</param>
	void ReportPageProblems(object owner, int count, ICommand? goToNext)
	{ }
}
