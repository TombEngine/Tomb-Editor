using CommunityToolkit.Mvvm.Messaging.Messages;
using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// Asks what keeps a project busy now, for a part of the application that has the session of Core and not its view model (the Scripting Studio, before a build of the script). The view model of the
/// session answers with <see cref="ProjectSessionViewModel.BusyTitle"/> while an operation runs, on a page or without one; when nothing runs, nobody answers.
/// </summary>
/// <param name="session">The session of Core that is asked about.</param>
public sealed class SessionBusyRequest(ProjectSession session) : RequestMessage<string>
{
	/// <summary>Gets the session of Core that is asked about.</summary>
	public ProjectSession Session { get; } = session;
}
