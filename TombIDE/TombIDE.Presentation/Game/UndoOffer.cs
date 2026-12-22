using System;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The Undo that the status bar offers after a change of the Game page. It belongs to the project of the page: the status bar shows it while that project is in front and drops it when the
/// project closes, so an Undo never runs on the files of another project. It waits while the page, or an operation without a page, writes something: the offer stays, and the click is answered when the project is idle.
/// </summary>
internal static class UndoOffer
{
	/// <summary>
	/// Reports a change with its Undo.
	/// </summary>
	/// <param name="services">What the page needs from the application.</param>
	/// <param name="session">The project that the change was made in.</param>
	/// <param name="busy">Whether the page writes something.</param>
	/// <param name="message">What was done.</param>
	/// <param name="undo">Takes the change back; it starts a write and does not wait for it.</param>
	public static void Report(GameServices services, ProjectSessionViewModel session, GameBusyState busy, string message, Action undo)
	{
		services.Status.Report(
			session,
			message,
			services.Text["TombIDE.Shell.Game.Undo"],
			() =>
			{
				if (busy.IsIdle && !session.HasOperation)
					undo();
				else
					Report(services, session, busy, message, undo);
			});
	}
}
