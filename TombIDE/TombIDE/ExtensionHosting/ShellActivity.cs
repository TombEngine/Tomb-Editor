using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.Localization;
using System.Windows.Interop;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombLib.Extensions.Hosting;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Keeps the commands that extensions run out of what TombIDE is in the middle of: a window that waits for the user, a page that works, such as one that makes a project or updates the engine, and a
/// build of the levels of the project in front.
/// </summary>
/// <param name="shell">Holds the open projects and the pages without one.</param>
/// <param name="text">The texts.</param>
internal sealed class ShellActivity(ShellViewModel shell, Localizer text) : IProgramActivity
{
	/// <inheritdoc/>
	public string? GetBusyReason()
	{
		if (ComponentDispatcher.IsThreadModal)
			return text["TombIDE.Shell.Extensions.WindowOpen"];

		if (shell.ActiveSession is not { } session)
			return shell.StartPage.CanLeave ? null : text["TombIDE.Shell.Extensions.PageWorks"];

		if (!session.CanLeaveCurrentPage)
			return text.Format("TombIDE.Shell.Busy.Message", session.Name, session.BusyTitle);

		// The Level Manager can be left while it builds, so the page does not tell.
		BuildRunningRequest build = session.Messenger.Send(new BuildRunningRequest(session.Session));

		return build is { HasReceivedResponse: true, Response: true } ? text.Format("TombIDE.Shell.Extensions.Building", session.Name) : null;
	}
}
