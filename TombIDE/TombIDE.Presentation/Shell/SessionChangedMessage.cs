using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The project of a session is another one: its document was written, or it was renamed or moved. The shell publishes it on the UI thread, after its own properties are up to date, so that
/// the pages of the session (the levels, the plugins, the Game page) read the project again without each of them listening to the session of Core and bringing its changes to the UI thread.
/// </summary>
/// <param name="Session">The session of Core whose project changed; a recipient ignores the message of another session.</param>
public sealed record SessionChangedMessage(ProjectSession Session);
