using CommunityToolkit.Mvvm.Messaging.Messages;
using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Asks whether the levels of a session are being built now, for a page that is made while a build runs and so missed the <see cref="BuildStateChangedMessage"/> that told it. The build output of
/// the session answers; when there is none (the Level Manager was not shown yet) nobody does, and no build runs.
/// </summary>
/// <param name="session">The session of Core whose levels are asked about.</param>
public sealed class BuildRunningRequest(ProjectSession session) : RequestMessage<bool>
{
	/// <summary>Gets the session of Core whose levels are asked about.</summary>
	public ProjectSession Session { get; } = session;
}
