using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The build of the levels of a session started or ended. The build output of the Level Manager publishes it when its running state changes, so that a page of another feature that must not
/// work while Tomb Editor writes into the engine folder (the Update Engine page) follows it without a pointer to the Level Manager page.
/// </summary>
/// <param name="Session">The session of Core whose levels are built; a recipient ignores the message of another session.</param>
/// <param name="IsBuilding"><see langword="true"/> while a build runs or waits; <see langword="false"/> when it ended.</param>
public sealed record BuildStateChangedMessage(ProjectSession Session, bool IsBuilding);
