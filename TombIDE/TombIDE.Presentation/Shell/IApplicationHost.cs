namespace TombIDE.Presentation.Shell;

/// <summary>
/// What the shell asks of the application that hosts it: to end, and to start again after it ended (plan step 4.8). The WPF layer implements it over the main window and the entry
/// point; a test records the calls.
/// </summary>
public interface IApplicationHost
{
	/// <summary>
	/// Closes the main window, which asks the shell through the close gate (the review, the unsaved work of every studio) and ends the application when the shell agrees.
	/// </summary>
	void Exit();

	/// <summary>
	/// Asks for a new process to start after this one ended. It waits for this process to exit before it opens anything, so the two never hold the same files, locks or log at once.
	/// </summary>
	/// <param name="projectFile">The project file that the new process opens, or <see langword="null"/> to show the start pages.</param>
	void RequestRelaunch(string? projectFile);
}
