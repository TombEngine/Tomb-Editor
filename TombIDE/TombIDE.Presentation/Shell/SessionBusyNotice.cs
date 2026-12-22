using Nickelony.Toolkit.Localization;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// Stops an action of the user on a project in whose folders an operation without a page works (<see cref="ProjectSessionViewModel.BeginOperation"/>, such as an engine update of an agent): the page in front
/// is idle then and its buttons are on, and two operations would change the same files.
/// </summary>
internal static class SessionBusyNotice
{
	/// <summary>
	/// Tells the user what runs, when something does.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="status">Shows the message.</param>
	/// <param name="text">The texts.</param>
	/// <returns><see langword="true"/> when an operation runs and the action must not start.</returns>
	public static bool RefuseWhileBusy(this ProjectSessionViewModel session, IShellStatus status, Localizer text)
	{
		if (!session.HasOperation)
			return false;

		status.Report(text.Format("TombIDE.Shell.Busy.Message", session.Name, session.BusyTitle));

		return true;
	}
}
