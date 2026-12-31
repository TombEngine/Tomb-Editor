using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// The studio of a session changed script files that nobody was working in (a level was registered and its script generated). The studio of a session publishes it, whichever thread it is on, and
/// the view model of that session draws attention to the Script mode until the page is opened. It replaces the event of the studio contract and the hops of the host, the session and the
/// sidebar that each passed it on: the studio no longer has to be known to the shell by an event that the shell must move to the next studio when a rename of the project folder makes one.
/// </summary>
/// <param name="Session">The session of Core whose studio changed the content; a recipient ignores the message of another session.</param>
public sealed record StudioContentChangedMessage(ProjectSession Session);
